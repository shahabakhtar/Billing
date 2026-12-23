using Billing.Application.Abstractions;
using Billing.Application.AppJobs;
using Billing.Application.Common;
using Billing.Application.DTO;
using Billing.Application.Emails;
using Billing.Application.Exceptions;
using Billing.Application.Helpers;
using Billing.Application.Pagination;
using Billing.Application.Specifications;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Microsoft.Extensions.Logging;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.Application.Services;

/// <summary>Creates organizations from the admin portal (see "Creating an organization" in the roadmap).</summary>
public sealed class OrganizationService
{
    private readonly IOrganizationRepository _organizations;
    private readonly IPlanRepository _plans;
    private readonly IApplicationRepository _applications;
    private readonly IRegionRepository _regions;
    private readonly IUserRepository _users;
    private readonly IInvoiceRepository _invoices;
    private readonly ICompanyProfileRepository _company;
    private readonly IEmailService _emails;
    private readonly PolarPaymentService _polarPayments;
    private readonly ICurrentUser _currentUser;
    private readonly ISuitesClient _suites;
    private readonly IAppJobQueue _jobs;
    private readonly TimeProvider _clock;
    private readonly ILogger<OrganizationService> _logger;

    public OrganizationService(
        IOrganizationRepository organizations,
        IPlanRepository plans,
        IApplicationRepository applications,
        IRegionRepository regions,
        IUserRepository users,
        IInvoiceRepository invoices,
        ICompanyProfileRepository company,
        IEmailService emails,
        PolarPaymentService polarPayments,
        ICurrentUser currentUser,
        ISuitesClient suites,
        IAppJobQueue jobs,
        TimeProvider clock,
        ILogger<OrganizationService> logger)
    {
        _organizations = organizations;
        _plans = plans;
        _applications = applications;
        _regions = regions;
        _users = users;
        _invoices = invoices;
        _company = company;
        _emails = emails;
        _polarPayments = polarPayments;
        _currentUser = currentUser;
        _suites = suites;
        _jobs = jobs;
        _clock = clock;
        _logger = logger;
    }

    // Filters: interval, seatBillingModel, hasTrial. Search matches plan and application names. Only the region's Cash price is loaded.
    public async Task<OrganizationPlanOptionsDto> GetPlanOptions(string? countryCode, PaginationRequest? request, CancellationToken cancellationToken = default)
    {
        var (code, _) = await FindCountry(countryCode, cancellationToken);
        var region = await FindRegion(code, cancellationToken);
        var specification = new PlanSpecification
        {
            AnyPriceRegionId = region.Id,
            IncludeActivePricesInRegionId = region.Id,
            IsUnrestricted = await IsOwner(cancellationToken) ? null : false,
            IncludeApplications = true,
            SearchTerm = string.IsNullOrWhiteSpace(request?.SearchTerm) ? null : request.SearchTerm,
            SearchApplicationNames = true,
            SortBy = "name"
        };
        specification.BindFilters(request?.Filters);
        var page = await _plans.GetPaginatedListBySpec(specification, new PaginationRequest
        {
            PageNumber = Math.Max(1, request?.PageNumber ?? 1),
            PageSize = Math.Clamp(request?.PageSize ?? 10, 1, OrganizationReadService.MaxPageSize)
        });
        return new OrganizationPlanOptionsDto(page.Items.Select(plan => ToOption(plan, region.Id)).ToList(), page.TotalItems, page.PageNumber, page.PageSize)
        {
            Region = region
        };
    }

    public async Task<CreatedOrganizationDto> Create(CreateOrganizationRequest request, CancellationToken cancellationToken = default)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var (countryCode, countryName) = await FindCountry(request.CountryCode, cancellationToken);
        var region = await FindRegion(countryCode, cancellationToken);

        var plan = await _plans.GetBySpec(new PlanSpecification
        {
            Id = request.PlanId,
            CashPriceRegionId = region.Id,
            IncludeApplications = true,
            IncludePrices = true
        }) ?? throw new UserVisibleException(
            $"This plan can't be given to an organization in {countryName}: it isn't on sale or has no Cash price in the {region.Name} region.",
            key: nameof(request.PlanId));
        if (plan.IsUnrestricted && !await IsOwner(cancellationToken))
            throw new UserVisibleException("Only Owners can give the Unrestricted plan.", key: nameof(request.PlanId));
        var version = plan.Versions.Single(item => item.IsCurrent);
        var polarPrice = BillingPricing.PolarPrice(version, region.Id);
        var cashPrice = BillingPricing.CashPrice(version, region.Id);
        // Prefer the Polar price when it exists; fall back to Cash.
        var price = (polarPrice ?? cashPrice)!;
        var applicationIds = version.Applications.Select(item => item.ApplicationId).ToList();
        var applications = await _applications.GetListBySpec(new ApplicationSpecification { Ids = applicationIds, IncludeFeatures = true });

        var ownerEmail = request.Owner.Email.Trim();
        var existingOwner = await _users.GetBySpec(new UserSpecification
        {
            IgnoreQueryFilters = true,
            Email = ownerEmail,
            MatchEmailExactly = true
        });
        if (existingOwner is { Portal: Portal.System })
            throw new UserVisibleException("This email belongs to an admin of this portal. Use another email for the owner.",
                key: $"{nameof(request.Owner)}.{nameof(request.Owner.Email)}");
        var newOwner = existingOwner == null
            ? new User
            {
                Id = Guid.NewGuid(),
                // Organization users have no sign-in here yet; products manage their own accounts and roles.
                Portal = Portal.ServicePortal,
                Email = ownerEmail,
                UserName = ownerEmail,
                FirstName = request.Owner.FirstName.Trim(),
                LastName = request.Owner.LastName.Trim(),
                AuthStatus = AuthStatus.None
            }
            : null;
        var owner = existingOwner ?? newOwner!;

        var organization = await NewOrganization(request, countryCode, region, owner.Id, now, cancellationToken);
        var includesSuites = applicationIds.Contains(Applications.SuitesId);
        if (includesSuites)
            await CheckOwnerForSuitesAsync(organization.Slug, ownerEmail, $"{nameof(request.Owner)}.{nameof(request.Owner.Email)}", cancellationToken);
        var company = await _company.GetProfileAsync(cancellationToken);
        var parties = InvoiceParties.For(company, organization, countryName, owner.Email);
        var built = FirstSubscription.Build(
            organization.Id, countryCode, plan, version, price, applications, request.Extras, parties, now);

        using var transaction = _invoices.BeginTransaction();
        var number = await _invoices.NextNumberAsync(now.Year, cancellationToken);
        built.Invoice.Number = InvoiceNumber.Format(now.Year, number);
        var ownerFullName = $"{request.Owner.FirstName.Trim()} {request.Owner.LastName.Trim()}".Trim();
        var isPolarInvoice = polarPrice != null && cashPrice == null;
        if (isPolarInvoice)
        {
            await _polarPayments.QueueInvoiceEmailAsync(built.Invoice, owner.Email, ownerFullName,
                request.Owner.FirstName.Trim(), organization.Name, cancellationToken);
        }
        else
        {
            await _emails.QueueAsync(owner.Email, ownerFullName,
                WelcomeEmail(request.Owner.FirstName.Trim(), organization.Name, plan, region, version, applications, request.Extras,
                    built, company, DateOnly.FromDateTime(now)),
                built.Invoice.Id);
        }

        var result = await _organizations.SaveNewAsync(organization, newOwner, built.Subscription, built.Invoice, cancellationToken);
        if (result == OrganizationSaveResult.SlugUsed)
            throw new UserVisibleException("Another organization with this name was created at the same moment. Try again.", showToast: true);
        if (result == OrganizationSaveResult.OwnerEmailUsed)
            throw new UserVisibleException("This email was used for another account at the same moment. Try again.",
                key: $"{nameof(request.Owner)}.{nameof(request.Owner.Email)}");
        await transaction.CommitAsync(cancellationToken);

        // Queued only after the commit, so the job always finds the organization.
        if (includesSuites)
            _jobs.QueueSuitesSetup(organization.Id, _currentUser.UserId);

        return new CreatedOrganizationDto
        {
            Id = organization.Id,
            SuitesSetupQueued = includesSuites,
            Slug = organization.Slug,
            OwnerUserId = owner.Id,
            SubscriptionId = built.Subscription.Id,
            SubscriptionStatus = built.Subscription.Status,
            InvoiceId = built.Invoice.Id,
            InvoiceNumber = built.Invoice.Number,
            InvoiceStatus = built.Invoice.Status,
            Currency = built.Invoice.Currency,
            InvoiceTotal = built.Invoice.Total,
            DueOn = built.Invoice.DueOn
        };
    }

    // Suits refuses an admin account as an owner, so that is said on the form. Suits being down never stops the create:
    // the setup job checks again and is retried.
    private async Task CheckOwnerForSuitesAsync(string slug, string ownerEmail, string emailKey, CancellationToken cancellationToken)
    {
        SuitesOrganizationCheck check;
        try
        {
            check = await _suites.CheckOrganizationAsync(slug, ownerEmail, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or TimeoutException)
        {
            _logger.LogWarning(exception, "Company Suits did not answer the owner check for {Slug}; the organization is created anyway.", slug);
            return;
        }
        if (check.OwnerIsAdminAccount)
            throw new UserVisibleException("This email belongs to a Company Suits admin. Use another email for the owner.", key: emailKey);
    }

    private async Task<Organization> NewOrganization(
        CreateOrganizationRequest request, string countryCode, RegionOptionDto region, Guid ownerId, DateTime now, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var slug = OrganizationSlug.FromName(name);
        var used = await _organizations.GetListBySpec(new OrganizationSpecification { SlugFamily = slug }, organization => organization.Slug);
        var id = Guid.NewGuid();
        var address = request.Address;
        var hasAddress = address != null && new[] { address.Line1, address.Line2, address.City, address.State, address.PostalCode }
            .Any(value => !string.IsNullOrWhiteSpace(value));
        return new Organization
        {
            Id = id,
            Name = name,
            Slug = OrganizationSlug.FirstFree(slug, used),
            IsActive = true,
            CreatedAt = now,
            // One trial per organization, ever: used up by its first subscription, with or without a trial.
            TrialUsedAt = now,
            Detail = new OrganizationDetail
            {
                Id = Guid.NewGuid(),
                TenantId = id,
                OwnerUserId = ownerId,
                LegalName = Clean(request.LegalName),
                RegistrationNumber = Clean(request.RegistrationNumber),
                Email = Clean(request.Email),
                PhoneNumber = Clean(request.PhoneNumber),
                Website = Clean(request.Website),
                CountryCode = countryCode,
                CompanySize = request.CompanySize,
                Industry = request.Industry,
                ReferralSource = request.ReferralSource,
                Address = hasAddress
                    ? new Address
                    {
                        Id = Guid.NewGuid(),
                        Line1 = Clean(address!.Line1),
                        Line2 = NullIfEmpty(address.Line2),
                        City = Clean(address.City),
                        State = NullIfEmpty(address.State),
                        PostalCode = NullIfEmpty(address.PostalCode),
                        CountryCode = countryCode
                    }
                    : null
            },
            Settings = new OrganizationSettings
            {
                Id = Guid.NewGuid(),
                TenantId = id,
                DefaultCurrency = region.Currency,
                TimeZone = "UTC",
                DateFormat = OrganizationSettings.DefaultDateFormat,
                TimeFormat = OrganizationSettings.DefaultTimeFormat,
                DateTimeFormat = OrganizationSettings.DefaultDateTimeFormat
            }
        };
    }

    private static OrganizationWelcomeEmail WelcomeEmail(
        string firstName, string organizationName, BillingPlan plan, RegionOptionDto region, BillingPlanVersion version,
        IReadOnlyCollection<ProductApplication> applications, IReadOnlyCollection<OrganizationExtraRequest> extras,
        FirstSubscription.Result built, CompanyProfile? company, DateOnly today)
    {
        var extrasByFeature = extras.ToDictionary(extra => extra.ApplicationFeatureId, extra => extra.Quantity);
        var summaries = version.Applications.OrderBy(item => item.SortOrder).Select(planApplication =>
        {
            var application = applications.First(item => item.Id == planApplication.ApplicationId);
            var parts = planApplication.Features
                .Where(feature => feature.IsEnabled)
                .Select(feature => (Plan: feature, Catalog: application.Features.First(item => item.Id == feature.ApplicationFeatureId)))
                .OrderBy(item => item.Catalog.SortOrder)
                .Select(item => FeatureSummary(item.Plan, item.Catalog, extrasByFeature.GetValueOrDefault(item.Catalog.Id)));
            return new WelcomeEmailApplication(application.Name, string.Join(", ", parts));
        }).ToList();

        string? extrasNote = null;
        if (extras.Count > 0)
        {
            var bought = extras.Select(extra =>
            {
                var feature = applications.SelectMany(application => application.Features.Select(item => (application, item)))
                    .First(pair => pair.item.Id == extra.ApplicationFeatureId);
                return $"{extra.Quantity} extra {feature.application.Name} {SubscriptionPlanCopy.ExtraLabel(feature.item)}";
            });
            extrasNote = built.Terms.InvoiceStatus == InvoiceStatus.Paid
                ? $"{string.Join(" and ", bought)} are included and ready to use."
                : $"The {string.Join(" and ", bought)} are on your first invoice. They can be used once it's paid.";
        }

        var companyAddress = company?.Address == null ? string.Empty : company.Address.ToText(company.Address.Country?.Name);
        return new OrganizationWelcomeEmail(
            firstName,
            organizationName,
            plan.Name,
            plan.Interval == BillingInterval.Yearly ? "Yearly" : "Monthly",
            region.Name,
            summaries,
            extrasNote,
            built.Terms.InvoiceStatus == InvoiceStatus.Paid ? null : built.Terms.TrialEndsOn,
            built.Invoice.Number,
            CurrencyRules.Format(built.Invoice.Total, built.Invoice.Currency),
            built.Terms.InvoiceStatus == InvoiceStatus.Paid,
            built.Terms.DueOn,
            built.Terms.PayableUntil,
            today,
            new WelcomeEmailCompany(company?.Name ?? string.Empty, company?.Email ?? string.Empty, company?.PhoneNumber ?? string.Empty, companyAddress));
    }

    // "10 users (+5 on order)", "unlimited boards", "leaves".
    private static string FeatureSummary(BillingPlanFeature plan, ApplicationFeature catalog, int extra)
    {
        if (catalog.Kind != FeatureKind.Quota)
            return catalog.Name.ToLowerInvariant();
        var label = SubscriptionPlanCopy.ExtraLabel(catalog);
        if (plan.IsUnlimited)
            return $"unlimited {label}";
        return extra > 0 ? $"{plan.Quantity} {label} (+{extra} on order)" : $"{plan.Quantity} {label}";
    }

    private OrganizationPlanOptionDto ToOption(BillingPlan plan, Guid regionId)
    {
        var version = plan.Versions.Single(item => item.IsCurrent);
        var price = (BillingPricing.PolarPrice(version, regionId) ?? BillingPricing.CashPrice(version, regionId))!;
        var extras = price.FeatureExtras.ToDictionary(extra => extra.BillingPlanFeatureId, extra => extra.ExtraPackAmount);
        return new OrganizationPlanOptionDto
        {
            Id = plan.Id,
            Name = plan.Name,
            Description = plan.Description,
            Interval = plan.Interval,
            IsPublic = plan.IsPublic,
            IsUnrestricted = plan.IsUnrestricted,
            TrialDays = version.TrialDays,
            SeatBillingModel = version.SeatBillingModel,
            PriceId = price.Id,
            Currency = price.Currency,
            Amount = price.Amount,
            GatewayName = price.Gateway.Name,
            IsCash = price.Gateway.IsCash,
            Applications = version.Applications.OrderBy(item => item.SortOrder).Select(application => new OrganizationPlanApplicationDto
            {
                ApplicationId = application.ApplicationId,
                Name = application.Application.Name,
                Features = application.Features
                    .Where(feature => feature.IsEnabled)
                    .OrderBy(feature => feature.ApplicationFeature.SortOrder)
                    .Select(feature => new OrganizationPlanFeatureDto
                    {
                        ApplicationFeatureId = feature.ApplicationFeatureId,
                        Code = feature.ApplicationFeature.Code,
                        Name = feature.ApplicationFeature.Name,
                        Kind = feature.ApplicationFeature.Kind,
                        UnitLabel = feature.ApplicationFeature.UnitLabel,
                        IsUnlimited = feature.IsUnlimited,
                        Quantity = feature.Quantity,
                        MaxAdditionalQuantity = feature.MaxAdditionalQuantity,
                        AdditionalQuantityStep = Math.Max(1, feature.AdditionalQuantityStep),
                        ExtraPackAmount = feature.MaxAdditionalQuantity > 0 && !feature.IsUnlimited ? extras.GetValueOrDefault(feature.Id) : null
                    })
                    .ToList()
            }).ToList()
        };
    }

    private async Task<(string Code, string Name)> FindCountry(string? countryCode, CancellationToken cancellationToken)
    {
        var code = countryCode?.Trim().ToUpperInvariant() ?? string.Empty;
        var name = code.Length == 2 ? await _regions.GetCountryNameAsync(code, cancellationToken) : null;
        return name == null
            ? throw new UserVisibleException("Choose a country from the list.", key: nameof(CreateOrganizationRequest.CountryCode))
            : (code, name);
    }

    private async Task<RegionOptionDto> FindRegion(string countryCode, CancellationToken cancellationToken)
        => await _regions.GetRegionForCountryAsync(countryCode, cancellationToken)
            ?? throw new UserVisibleException("There is no default region yet. Add a region before creating organizations.", showToast: true);

    // Owners are admins with the super flag or the super role.
    private async Task<bool> IsOwner(CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedException();
        var admin = await _users.GetBySpec(new UserSpecification { Id = userId, IgnoreQueryFilters = true });
        return admin != null && (admin.IsSuper || admin.Role?.IsSuper == true);
    }

    private static string Clean(string? value) => value?.Trim() ?? string.Empty;

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
