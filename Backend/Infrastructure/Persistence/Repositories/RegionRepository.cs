using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Application.Pagination;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Injectors;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class RegionRepository : GenericRepository<BillingRegion>, IRegionRepository
{
    public RegionRepository(BaseInjector<BillingRegion> baseInjector) : base(baseInjector)
    {
    }

    public Task<RegionDetailsDto?> GetRegionDetailsAsync(Guid id, CancellationToken cancellationToken = default)
        => _context.BillingRegions
            .AsNoTracking()
            .Where(region => region.Id == id)
            .Select(region => new RegionDetailsDto
            {
                Id = region.Id,
                Code = region.Code,
                Name = region.Name,
                Currency = region.Currency,
                IsActive = region.IsActive,
                IsDefault = region.IsDefault,
                HasPrices = _context.BillingPlanPrices.Any(price => price.BillingRegionId == region.Id && !price.Version.Plan.IsUnrestricted),
                Countries = region.Countries
                    .OrderBy(country => country.Country.Name)
                    .Select(country => new CountryDto { Code = country.CountryCode, Name = country.Country.Name })
                    .ToList(),
                Gateways = region.Gateways
                    .OrderBy(link => link.SortOrder)
                    .Select(link => new RegionGatewayDto
                    {
                        GatewayId = link.BillingGatewayId,
                        Code = link.Gateway.Code,
                        Name = link.Gateway.Name,
                        IsCash = link.Gateway.IsCash,
                        GatewayIsActive = link.Gateway.IsActive,
                        IsEnabled = link.IsEnabled,
                        SortOrder = link.SortOrder,
                        PriceCount = _context.BillingPlanPrices.Count(price =>
                            price.BillingGatewayId == link.BillingGatewayId && price.BillingRegionId == region.Id && !price.Version.Plan.IsUnrestricted)
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<PaginatedResponse<CountryOptionDto>> LookupCountriesAsync(
        string? searchTerm, PaginationRequest page, CancellationToken cancellationToken = default)
    {
        var countries = _context.Countries.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim().ToLower();
            countries = countries.Where(country => country.Name.ToLower().Contains(term) || country.Code.ToLower() == term);
        }

        var query = countries
            .OrderBy(country => country.Name)
            .Select(country => new CountryOptionDto
            {
                Code = country.Code,
                Name = country.Name,
                RegionId = _context.BillingCountries.Where(mapping => mapping.CountryCode == country.Code).Select(mapping => (Guid?)mapping.BillingRegionId).FirstOrDefault(),
                RegionName = _context.BillingCountries.Where(mapping => mapping.CountryCode == country.Code).Select(mapping => mapping.Region.Name).FirstOrDefault()
            });

        var total = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page.PageNumber - 1) * page.PageSize).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PaginatedResponse<CountryOptionDto>(items, total, page.PageNumber, page.PageSize);
    }

    public Task<bool> HasPricesAsync(Guid regionId, CancellationToken cancellationToken = default)
        => _context.BillingPlanPrices.AnyAsync(price => price.BillingRegionId == regionId && !price.Version.Plan.IsUnrestricted, cancellationToken);

    public async Task<RegionSaveResult> SaveRegionAsync(BillingRegion region, bool isNew, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Only one region may be default; clear the old one first so the unique index never sees two.
            if (region.IsDefault)
            {
                await _context.BillingRegions
                    .Where(other => other.IsDefault && other.Id != region.Id)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(other => other.IsDefault, false), cancellationToken);
            }

            if (isNew)
                _context.BillingRegions.Add(region);
            await _context.SaveChangesAsync(cancellationToken);
            await KeepUnrestrictedPlanPriceAsync(region, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return RegionSaveResult.Saved;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: AppDbContext.RegionCodeIndex or AppDbContext.RegionNameIndex
        } violation)
        {
            await transaction.RollbackAsync(cancellationToken);
            _context.ChangeTracker.Clear();
            return violation.ConstraintName == AppDbContext.RegionNameIndex ? RegionSaveResult.NameUsed : RegionSaveResult.CodeUsed;
        }
    }

    // The Unrestricted plan has a 0 Cash price in every region, in the region's currency (see UnrestrictedPlanSeeder).
    private async Task KeepUnrestrictedPlanPriceAsync(BillingRegion region, CancellationToken cancellationToken)
    {
        var versionId = await _context.BillingPlanVersions
            .Where(version => version.IsCurrent && version.Plan.IsUnrestricted)
            .Select(version => (Guid?)version.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (versionId == null)
            return;

        var cashId = await _context.BillingGateways.Where(gateway => gateway.Code == BillingGateways.Cash).Select(gateway => gateway.Id).SingleAsync(cancellationToken);
        var changed = await _context.BillingPlanPrices
            .Where(price => price.BillingPlanVersionId == versionId && price.BillingRegionId == region.Id && price.BillingGatewayId == cashId && price.IsActive)
            .ExecuteUpdateAsync(setters => setters.SetProperty(price => price.Currency, region.Currency), cancellationToken);
        if (changed > 0)
            return;

        _context.BillingPlanPrices.Add(new BillingPlanPrice
        {
            Id = Guid.NewGuid(),
            BillingPlanVersionId = versionId.Value,
            BillingRegionId = region.Id,
            BillingGatewayId = cashId,
            Currency = region.Currency,
            Amount = 0,
            CreatedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> IsNameUsedAsync(string name, Guid? exceptId, CancellationToken cancellationToken = default)
    {
        var lower = name.Trim().ToLower();
        return _context.BillingRegions.AnyAsync(region => region.Name.ToLower() == lower && region.Id != exceptId, cancellationToken);
    }

    public Task<List<string>> GetCodesStartingWithAsync(string prefix, CancellationToken cancellationToken = default)
        => _context.BillingRegions.AsNoTracking().Where(region => region.Code.StartsWith(prefix)).Select(region => region.Code).ToListAsync(cancellationToken);

    public async Task<List<string>> GetUnknownCountriesAsync(IReadOnlyCollection<string> countryCodes, CancellationToken cancellationToken = default)
    {
        var known = await _context.Countries
            .Where(country => countryCodes.Contains(country.Code))
            .Select(country => country.Code)
            .ToListAsync(cancellationToken);
        return countryCodes.Except(known).ToList();
    }

    public Task<List<CountryOptionDto>> GetCountriesInOtherRegionsAsync(
        Guid regionId, IReadOnlyCollection<string> countryCodes, CancellationToken cancellationToken = default)
        => _context.BillingCountries
            .Where(mapping => countryCodes.Contains(mapping.CountryCode) && mapping.BillingRegionId != regionId)
            .OrderBy(mapping => mapping.Country.Name)
            .Select(mapping => new CountryOptionDto
            {
                Code = mapping.CountryCode,
                Name = mapping.Country.Name,
                RegionId = mapping.BillingRegionId,
                RegionName = mapping.Region.Name
            })
            .ToListAsync(cancellationToken);

    public async Task<bool> AddCountryAsync(Guid regionId, string countryCode, CancellationToken cancellationToken = default)
    {
        _context.BillingCountries.Add(new BillingCountry { Id = Guid.NewGuid(), BillingRegionId = regionId, CountryCode = countryCode });
        return await TrySaveUniqueAsync(cancellationToken);
    }

    public async Task<bool> RemoveCountryAsync(Guid regionId, string countryCode, CancellationToken cancellationToken = default)
        => await _context.BillingCountries
            .Where(mapping => mapping.BillingRegionId == regionId && mapping.CountryCode == countryCode)
            .ExecuteDeleteAsync(cancellationToken) > 0;

    public async Task MoveCountryAsync(Guid regionId, string countryCode, CancellationToken cancellationToken = default)
    {
        var moved = await _context.BillingCountries
            .Where(mapping => mapping.CountryCode == countryCode)
            .ExecuteUpdateAsync(setters => setters.SetProperty(mapping => mapping.BillingRegionId, regionId), cancellationToken);
        if (moved == 0 && !await AddCountryAsync(regionId, countryCode, cancellationToken))
            // Another admin added it at the same moment; move that row instead.
            await _context.BillingCountries
                .Where(mapping => mapping.CountryCode == countryCode)
                .ExecuteUpdateAsync(setters => setters.SetProperty(mapping => mapping.BillingRegionId, regionId), cancellationToken);
    }

    // Organizations and subscriptions are tenant data, so the tenant filter is ignored: these are counts across every organization.
    public async Task<CountryRemovalImpactDto> GetCountryRemovalImpactAsync(
        Guid regionId, string countryCode, DateOnly today, int renewalWindowDays, CancellationToken cancellationToken = default)
    {
        var region = await _context.BillingRegions.AsNoTracking().SingleAsync(entity => entity.Id == regionId, cancellationToken);
        var countryName = await _context.Countries.Where(country => country.Code == countryCode).Select(country => country.Name)
            .SingleAsync(cancellationToken);
        var fallback = await _context.BillingRegions
            .AsNoTracking()
            .Where(entity => entity.IsDefault)
            .Select(entity => new RegionOptionDto
            {
                Id = entity.Id, Code = entity.Code, Name = entity.Name,
                Currency = entity.Currency, IsActive = entity.IsActive, IsDefault = entity.IsDefault
            })
            .FirstOrDefaultAsync(cancellationToken);
        var fallbackId = fallback?.Id;

        var organizations = _context.OrganizationDetails
            .IgnoreQueryFilters()
            .Where(detail => detail.CountryCode == countryCode)
            .Select(detail => detail.TenantId);
        var current = _context.TenantSubscriptions
            .IgnoreQueryFilters()
            .Where(subscription => subscription.IsCurrent && organizations.Contains(subscription.TenantId));
        var renewingBy = today.AddDays(renewalWindowDays);

        return new CountryRemovalImpactDto
        {
            CountryCode = countryCode,
            CountryName = countryName,
            RegionName = region.Name,
            FallbackRegion = fallback,
            FallsBackToSameRegion = fallbackId == regionId,
            Organizations = await organizations.CountAsync(cancellationToken),
            CurrentSubscriptions = await current.CountAsync(cancellationToken),
            RenewalsDueSoon = await current.CountAsync(subscription => subscription.CurrentPeriodEnd >= today
                && subscription.CurrentPeriodEnd <= renewingBy, cancellationToken),
            SubscriptionsWithoutFallbackPrice = await current.CountAsync(subscription => !_context.BillingPlanPrices
                .Any(price => price.IsActive
                    && price.BillingRegionId == fallbackId
                    && price.Version.IsCurrent
                    && price.Version.BillingPlanId == subscription.BillingPlanVersion.BillingPlanId), cancellationToken),
            RenewalsWindowDays = renewalWindowDays
        };
    }

    public Task<List<GatewayDto>> GetAllGatewaysAsync(CancellationToken cancellationToken = default)
        => _context.BillingGateways
            .AsNoTracking()
            .OrderByDescending(gateway => gateway.IsCash)
            .ThenBy(gateway => gateway.Name)
            .Select(gateway => new GatewayDto
            {
                Id = gateway.Id,
                Code = gateway.Code,
                Name = gateway.Name,
                IsCash = gateway.IsCash,
                IsMerchantOfRecord = gateway.IsMerchantOfRecord,
                SupportsSubscriptions = gateway.SupportsSubscriptions,
                SupportsSeats = gateway.SupportsSeats,
                IsActive = gateway.IsActive
            })
            .ToListAsync(cancellationToken);

    public Task<List<BillingGateway>> GetGatewaysAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
        => _context.BillingGateways.AsNoTracking().Where(gateway => ids.Contains(gateway.Id)).ToListAsync(cancellationToken);

    public Task<BillingGateway> GetCashGatewayAsync(CancellationToken cancellationToken = default)
        => _context.BillingGateways.AsNoTracking().SingleAsync(gateway => gateway.Code == BillingGateways.Cash, cancellationToken);

    public Task<List<BillingRegionGateway>> GetRegionGatewaysAsync(Guid regionId, CancellationToken cancellationToken = default)
        => _context.BillingRegionGateways
            .AsNoTracking()
            .Include(link => link.Gateway)
            .Where(link => link.BillingRegionId == regionId)
            .OrderBy(link => link.SortOrder)
            .ToListAsync(cancellationToken);

    public async Task<bool> AddGatewayAsync(Guid regionId, Guid gatewayId, bool isEnabled, CancellationToken cancellationToken = default)
    {
        var last = await _context.BillingRegionGateways
            .Where(link => link.BillingRegionId == regionId)
            .MaxAsync(link => (int?)link.SortOrder, cancellationToken);
        _context.BillingRegionGateways.Add(new BillingRegionGateway
        {
            Id = Guid.NewGuid(),
            BillingRegionId = regionId,
            BillingGatewayId = gatewayId,
            IsEnabled = isEnabled,
            SortOrder = (last ?? -1) + 1
        });
        return await TrySaveUniqueAsync(cancellationToken);
    }

    public Task RemoveGatewayAsync(Guid regionId, Guid gatewayId, CancellationToken cancellationToken = default)
        => _context.BillingRegionGateways
            .Where(link => link.BillingRegionId == regionId && link.BillingGatewayId == gatewayId)
            .ExecuteDeleteAsync(cancellationToken);

    public Task SetGatewayEnabledAsync(Guid regionId, Guid gatewayId, bool isEnabled, CancellationToken cancellationToken = default)
        => _context.BillingRegionGateways
            .Where(link => link.BillingRegionId == regionId && link.BillingGatewayId == gatewayId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(link => link.IsEnabled, isEnabled), cancellationToken);

    public async Task ReorderGatewaysAsync(Guid regionId, IReadOnlyList<Guid> gatewayIds, CancellationToken cancellationToken = default)
    {
        var links = await _context.BillingRegionGateways.Where(link => link.BillingRegionId == regionId).ToListAsync(cancellationToken);
        foreach (var link in links)
            link.SortOrder = gatewayIds.ToList().IndexOf(link.BillingGatewayId);
        await _context.SaveChangesAsync(cancellationToken);
    }

    // A unique index refusing the row (a country already in a region, a gateway already attached) means "not added".
    private async Task<bool> TrySaveUniqueAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            _context.ChangeTracker.Clear();
            return false;
        }
    }

    // Money records belong to organizations, so the tenant filter is ignored: these are counts across every organization.
    public async Task<GatewayImpactDto> GetGatewayImpactAsync(
        Guid regionId, BillingGateway gateway, DateOnly today, int renewalWindowDays, CancellationToken cancellationToken = default)
    {
        var subscriptionsInRegion = _context.SubscriptionPlanPrices
            .IgnoreQueryFilters()
            .Where(price => price.BillingRegionId == regionId)
            .Select(price => price.TenantSubscriptionId);
        var invoicesInRegion = _context.BillingInvoices
            .IgnoreQueryFilters()
            .Where(invoice => subscriptionsInRegion.Contains(invoice.TenantSubscriptionId));
        var unpaid = new[] { InvoiceStatus.Open, InvoiceStatus.Overdue, InvoiceStatus.PartiallyPaid };
        var renewingBy = today.AddDays(renewalWindowDays);

        var paymentsInProgress = await _context.BillingInvoicePayments
            .IgnoreQueryFilters()
            .CountAsync(payment => payment.BillingGatewayId == gateway.Id
                && payment.Status == PaymentStatus.Pending
                && invoicesInRegion.Any(invoice => invoice.Id == payment.BillingInvoiceId), cancellationToken);
        var unpaidInvoices = await invoicesInRegion.CountAsync(invoice => unpaid.Contains(invoice.Status), cancellationToken);
        var renewalsDueSoon = await _context.TenantSubscriptions
            .IgnoreQueryFilters()
            .CountAsync(subscription => subscription.IsCurrent
                && subscriptionsInRegion.Contains(subscription.Id)
                && subscription.CurrentPeriodEnd >= today
                && subscription.CurrentPeriodEnd <= renewingBy, cancellationToken);
        var otherOnlineEnabled = await _context.BillingRegionGateways
            .AnyAsync(link => link.BillingRegionId == regionId
                && link.BillingGatewayId != gateway.Id
                && link.IsEnabled
                && link.Gateway.IsActive
                && !link.Gateway.IsCash, cancellationToken);
        var priceCount = await _context.BillingPlanPrices
            .CountAsync(price => price.BillingGatewayId == gateway.Id && price.BillingRegionId == regionId && !price.Version.Plan.IsUnrestricted, cancellationToken);

        return new GatewayImpactDto
        {
            GatewayId = gateway.Id,
            GatewayName = gateway.Name,
            PaymentsInProgress = paymentsInProgress,
            UnpaidInvoices = unpaidInvoices,
            RenewalsDueSoon = renewalsDueSoon,
            RenewalsWindowDays = renewalWindowDays,
            IsLastOnlineGateway = !gateway.IsCash && !otherOnlineEnabled,
            PriceCount = priceCount
        };
    }

    public Task<string?> GetCountryNameAsync(string countryCode, CancellationToken cancellationToken = default)
    {
        var code = countryCode.Trim().ToUpperInvariant();
        return _context.Countries.AsNoTracking()
            .Where(country => country.Code == code)
            .Select(country => (string?)country.Name)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<RegionOptionDto?> GetRegionForCountryAsync(string countryCode, CancellationToken cancellationToken = default)
    {
        var code = countryCode.Trim().ToUpperInvariant();
        return await _context.BillingCountries
                .AsNoTracking()
                .Where(mapping => mapping.CountryCode == code && mapping.Region.IsActive)
                .Select(mapping => new RegionOptionDto
                {
                    Id = mapping.Region.Id, Code = mapping.Region.Code, Name = mapping.Region.Name,
                    Currency = mapping.Region.Currency, IsActive = mapping.Region.IsActive, IsDefault = mapping.Region.IsDefault
                })
                .FirstOrDefaultAsync(cancellationToken)
            ?? await _context.BillingRegions
                .AsNoTracking()
                .Where(region => region.IsDefault)
                .Select(region => new RegionOptionDto
                {
                    Id = region.Id, Code = region.Code, Name = region.Name,
                    Currency = region.Currency, IsActive = region.IsActive, IsDefault = region.IsDefault
                })
                .FirstOrDefaultAsync(cancellationToken);
    }
}
