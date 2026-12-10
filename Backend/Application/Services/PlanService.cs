using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Helpers;
using Billing.Application.Pagination;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Services;

/// <summary>
/// Plans are created as drafts and edited in steps; they go on sale only when published. Plans are never deleted.
/// Running subscriptions keep their own copy, so an edit applies from the next renewal.
/// </summary>
public sealed class PlanService
{
    public const int MaxPageSize = 100;

    private readonly IPlanRepository _plans;
    private readonly TimeProvider _clock;

    public PlanService(IPlanRepository plans, TimeProvider clock)
    {
        _plans = plans;
        _clock = clock;
    }

    public Task<PaginatedResponse<PlanDto>> GetList(PaginationRequest? request)
    {
        var specification = new PlanSpecification
        {
            SearchTerm = string.IsNullOrWhiteSpace(request?.SearchTerm) ? null : request.SearchTerm,
            SortBy = request?.SortBy ?? "",
            SortDescending = string.Equals(request?.SortMode, "desc", StringComparison.OrdinalIgnoreCase)
        };
        specification.BindFilters(request?.Filters);
        return _plans.GetPaginatedListBySpec(specification, Page(request), plan => new PlanDto
        {
            Id = plan.Id,
            Code = plan.Code,
            Name = plan.Name,
            Interval = plan.Interval,
            IsActive = plan.IsActive,
            IsPublic = plan.IsPublic,
            Status = plan.Versions.Where(version => version.IsCurrent).Select(version => version.Status).FirstOrDefault(),
            TrialDays = plan.Versions.Where(version => version.IsCurrent).Select(version => version.TrialDays).FirstOrDefault(),
            ApplicationCount = plan.Versions.Where(version => version.IsCurrent).SelectMany(version => version.Applications).Count(),
            PriceCount = plan.Versions.Where(version => version.IsCurrent).SelectMany(version => version.Prices).Count(price => price.IsActive),
            CreatedAt = plan.CreatedAt
        });
    }

    public async Task<PlanDetailsDto> Get(Guid id, CancellationToken cancellationToken = default)
        => await _plans.GetDetailsAsync(id, cancellationToken) ?? throw new NotFoundException("Plan", id);

    public async Task<PlanDetailsDto> Create(SavePlanRequest request, CancellationToken cancellationToken = default)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var version = new BillingPlanVersion
        {
            Id = Guid.NewGuid(),
            VersionNumber = 1,
            Status = BillingPlanVersionStatus.Draft,
            IsCurrent = true,
            TrialDays = request.TrialDays,
            CreatedAt = now
        };
        var plan = new BillingPlan
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Description = (request.Description ?? string.Empty).Trim(),
            Interval = request.Interval,
            IsPublic = request.IsPublic,
            IsActive = false,
            CreatedAt = now,
            Versions = [version]
        };
        await EnsureNameFree(plan.Name, null, cancellationToken);

        // Two admins saving at once can pick the same code; the unique code index refuses the second, which then takes the next free suffix.
        for (var attempt = 1; ; attempt++)
        {
            plan.Code = await NextCode(request.Code, plan.Name, exceptCode: null, cancellationToken);
            var result = await _plans.TrySaveAsync(plan, isNew: true, expectedVersion: null, cancellationToken);
            if (result == PlanSaveResult.Saved)
                break;
            if (result == PlanSaveResult.NameTaken)
                throw NameTaken(plan.Name);
            if (attempt == 3)
                throw new UserVisibleException("The plan couldn't be saved. Try again.", key: nameof(SavePlanRequest.Code));
        }

        return await Get(plan.Id, cancellationToken);
    }

    public async Task<PlanDetailsDto> Update(Guid id, SavePlanRequest request, CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        await EnsureNameFree(name, id, cancellationToken);

        for (var attempt = 1; ; attempt++)
        {
            var plan = await _plans.GetForEditAsync(id, cancellationToken) ?? throw new NotFoundException("Plan", id);
            if (request.Version != null && request.Version != plan.Version)
                throw ChangedByOthers();

            var hasSubscriptions = await _plans.HasSubscriptionsAsync(id, cancellationToken);
            if (plan.Interval != request.Interval && hasSubscriptions)
                throw new UserVisibleException(
                    $"Organizations have subscribed to {plan.Name}, so its interval can't change. Create another plan for another interval.",
                    key: nameof(SavePlanRequest.Interval));

            var code = await NextCode(request.Code, name, plan.Code, cancellationToken);
            if (hasSubscriptions && !string.Equals(code, plan.Code, StringComparison.OrdinalIgnoreCase))
                throw new UserVisibleException(
                    $"Organizations have subscribed to {plan.Name}, so its code can't change.",
                    key: nameof(SavePlanRequest.Code));

            plan.Name = name;
            plan.Code = code;
            plan.Description = (request.Description ?? string.Empty).Trim();
            plan.Interval = request.Interval;
            plan.IsPublic = request.IsPublic;
            // Always set, so the plan row is saved and its concurrency check runs even when only the trial days change.
            plan.UpdatedAt = _clock.GetUtcNow().UtcDateTime;
            foreach (var version in plan.Versions)
                version.TrialDays = request.TrialDays;

            switch (await _plans.TrySaveAsync(plan, isNew: false, request.Version, cancellationToken))
            {
                case PlanSaveResult.Saved:
                    return await Get(id, cancellationToken);
                case PlanSaveResult.NameTaken:
                    throw NameTaken(name);
                case PlanSaveResult.ChangedByOthers:
                    throw ChangedByOthers();
                case PlanSaveResult.CodeTaken when attempt == 3:
                    throw new UserVisibleException("The plan couldn't be saved. Try again.", key: nameof(SavePlanRequest.Code));
            }
        }
    }

    /// <summary>Whether another plan already has this name, ignoring case and outer spaces. Pass the plan being edited as exceptId.</summary>
    public async Task<PlanNameTakenDto> NameTaken(string? name, Guid? exceptId, CancellationToken cancellationToken = default)
        => new() { Taken = !string.IsNullOrWhiteSpace(name) && await _plans.NameTakenAsync(name, exceptId, cancellationToken) };

    /// <summary>Whether another plan already has this code, ignoring case and outer spaces. Pass the plan being edited as exceptId.</summary>
    public async Task<PlanCodeTakenDto> CodeTaken(string? code, Guid? exceptId, CancellationToken cancellationToken = default)
        => new() { Taken = PlanCode.FromRequest(code) != null && await _plans.CodeTakenAsync(code!, exceptId, cancellationToken) };

    private async Task<string> NextCode(string? requested, string name, string? exceptCode, CancellationToken cancellationToken)
    {
        var baseCode = PlanCode.FromRequest(requested) ?? PlanCode.FromName(name);
        var taken = await _plans.CodesStartingWithAsync(baseCode, cancellationToken);
        if (exceptCode != null)
            taken.RemoveAll(code => string.Equals(code, exceptCode, StringComparison.OrdinalIgnoreCase));
        var code = PlanCode.FirstFree(baseCode, taken);
        if (code.Length <= PlanCode.MaxLength)
            return code;
        throw new UserVisibleException(
            "That code is already used, and the next one is too long. Choose another code.",
            key: nameof(SavePlanRequest.Code));
    }

    private async Task EnsureNameFree(string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await _plans.NameTakenAsync(name, exceptId, cancellationToken))
            throw NameTaken(name);
    }

    private static UserVisibleException NameTaken(string name)
        => new($"A plan called {name} already exists.", key: nameof(SavePlanRequest.Name));

    private static UserVisibleException ChangedByOthers()
        => new("Someone else changed this plan. Reload it and try again.", key: nameof(SavePlanRequest.Version));

    private static PaginationRequest Page(PaginationRequest? request) => new()
    {
        PageNumber = Math.Max(1, request?.PageNumber ?? 1),
        PageSize = Math.Clamp(request?.PageSize ?? 10, 1, MaxPageSize)
    };
}
