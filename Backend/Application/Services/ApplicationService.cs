using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Pagination;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities;

namespace Billing.Application.Services;

/// <summary>
/// Applications and features are defined in code. Admins view them and disable a feature for every organization
/// at once. Mandatory features can never be disabled.
/// </summary>
public sealed class ApplicationService
{
    public const int MaxPageSize = 100;

    private readonly IApplicationRepository _applications;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _clock;

    public ApplicationService(IApplicationRepository applications, ICurrentUser currentUser, TimeProvider clock)
    {
        _applications = applications;
        _currentUser = currentUser;
        _clock = clock;
    }

    public Task<PaginatedResponse<ApplicationDto>> GetList(PaginationRequest? request)
    {
        var specification = new ApplicationSpecification
        {
            SearchTerm = string.IsNullOrWhiteSpace(request?.SearchTerm) ? null : request.SearchTerm
        };
        specification.BindFilters(request?.Filters);
        var page = new PaginationRequest
        {
            PageNumber = Math.Max(1, request?.PageNumber ?? 1),
            PageSize = Math.Clamp(request?.PageSize ?? 10, 1, MaxPageSize)
        };
        var now = Now();

        return _applications.GetPaginatedListBySpec(specification, page, application => new ApplicationDto
        {
            Id = application.Id,
            Code = application.Code,
            Name = application.Name,
            Description = application.Description,
            IsActive = application.IsActive,
            FeatureCount = application.Features.Count,
            DisabledFeatureCount = application.Features.Count(feature =>
                (feature.IsDisabled && (feature.DisabledUntil == null || feature.DisabledUntil > now))
                || (feature.ParentFeature != null && feature.ParentFeature.IsDisabled
                    && (feature.ParentFeature.DisabledUntil == null || feature.ParentFeature.DisabledUntil > now)))
        });
    }

    public async Task<ApplicationDetailsDto> Get(Guid id, CancellationToken cancellationToken = default)
        => await _applications.GetDetailsAsync(id, Now(), cancellationToken) ?? throw new NotFoundException("Application", id);

    public async Task<List<ApplicationFeatureHistoryDto>> GetFeatureHistory(Guid applicationId, Guid featureId, CancellationToken cancellationToken = default)
    {
        await FeatureAsync(applicationId, featureId, cancellationToken);
        return await _applications.GetFeatureHistoryAsync(featureId, cancellationToken);
    }

    public async Task<ApplicationDetailsDto> DisableFeature(Guid applicationId, Guid featureId, DisableFeatureRequest request, CancellationToken cancellationToken = default)
    {
        var feature = await FeatureAsync(applicationId, featureId, cancellationToken);
        var now = Now();
        if (feature.IsMandatory)
            throw new UserVisibleException($"{feature.Name} is required in every plan of {feature.Application.Name}, so it can't be disabled.");
        if (!feature.Application.IsActive)
            throw new UserVisibleException($"{feature.Application.Name} is inactive, so its features can't be disabled.");
        if (request.Until != null && request.Reason == FeatureDisabledReason.Deprecated)
            throw new UserVisibleException("A deprecated feature has no end time. Enable it by hand if it comes back.", key: nameof(DisableFeatureRequest.Until));
        if (request.Until != null && request.Until <= now)
            throw new UserVisibleException("Choose a time in the future.", key: nameof(DisableFeatureRequest.Until));

        var message = string.IsNullOrWhiteSpace(request.Message) ? null : request.Message.Trim();
        feature.IsDisabled = true;
        feature.DisabledReason = request.Reason;
        feature.DisabledMessage = message;
        feature.DisabledUntil = request.Until;
        feature.DisabledAt = now;
        feature.DisabledBy = UserId();

        await _applications.SaveFeatureChangeAsync(History(feature, ApplicationFeatureChange.Disabled, now, request.Reason, message, request.Until), cancellationToken);
        return await Get(applicationId, cancellationToken);
    }

    public async Task<ApplicationDetailsDto> EnableFeature(Guid applicationId, Guid featureId, CancellationToken cancellationToken = default)
    {
        var feature = await FeatureAsync(applicationId, featureId, cancellationToken);
        if (!feature.IsDisabled)
            throw new UserVisibleException($"{feature.Name} is not disabled.");

        var now = Now();
        feature.IsDisabled = false;
        feature.DisabledReason = null;
        feature.DisabledMessage = null;
        feature.DisabledUntil = null;
        feature.DisabledAt = null;
        feature.DisabledBy = null;

        await _applications.SaveFeatureChangeAsync(History(feature, ApplicationFeatureChange.Enabled, now), cancellationToken);
        return await Get(applicationId, cancellationToken);
    }

    private async Task<ApplicationFeature> FeatureAsync(Guid applicationId, Guid featureId, CancellationToken cancellationToken)
        => await _applications.GetFeatureAsync(applicationId, featureId, cancellationToken) ?? throw new NotFoundException("Feature", featureId);

  
    public Task<int> EnableExpiredFeatures(CancellationToken cancellationToken = default)
        => _applications.EnableExpiredFeaturesAsync(Now(), cancellationToken);

    private ApplicationFeatureHistory History(
        ApplicationFeature feature, ApplicationFeatureChange change, DateTime now,
        FeatureDisabledReason? reason = null, string? message = null, DateTime? until = null) => new()
    {
        Id = Guid.NewGuid(),
        ApplicationFeatureId = feature.Id,
        Change = change,
        Reason = reason,
        Message = message,
        Until = until,
        ChangedBy = UserId(),
        ChangedAt = now
    };

    private Guid UserId() => _currentUser.UserId ?? throw new UnauthorizedException();

    private DateTime Now() => _clock.GetUtcNow().UtcDateTime;
}
