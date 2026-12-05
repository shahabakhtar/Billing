# 00 — Regions, countries, and gateways

**Status:** Done  

**Depends on:** none  
**Blocks:** 01, 03

## Goal

Add the geography and payment-availability catalog. Every later price and checkout path depends on region → currency and region → gateways.

All four classes are catalog-only. They do **not** implement `ITenant`.

## Classes

### `BillingRegion.cs`

```csharp
public class BillingRegion : IEntity
{
    public Guid Id { get; set; }
    public string Code { get; set; }          // "us", "me", "sa"
    public string Name { get; set; }
    public Currency Currency { get; set; }    // existing enum
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    public List<BillingCountry> Countries { get; set; } = new();
    public List<BillingRegionGateway> Gateways { get; set; } = new();
}
```

Unique `Code`. One region = one list currency.

### `BillingCountry.cs`

```csharp
public class BillingCountry : IEntity
{
    public Guid Id { get; set; }
    public string Code { get; set; }          // ISO 3166-1 alpha-2: "PK", "AE", "US"
    public string Name { get; set; }
    public Guid BillingRegionId { get; set; }
    public BillingRegion Region { get; set; }
    public bool IsActive { get; set; } = true;
}
```

Unique `Code`. A country belongs to exactly one region.

### `BillingGateway.cs`

```csharp
public class BillingGateway : IEntity
{
    public Guid Id { get; set; }
    public string Code { get; set; }          // "stripe", "jazzcash", "easypaisa"
    public string Name { get; set; }
    public bool SupportsSeats { get; set; }
    public bool IsMerchantOfRecord { get; set; }
    public bool SupportsSubscriptions { get; set; }
    public bool IsActive { get; set; } = true;
}
```

Unique `Code`. Secrets stay in configuration or a secrets store, not on this row.

### `BillingRegionGateway.cs`

```csharp
public class BillingRegionGateway : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingRegionId { get; set; }
    public BillingRegion Region { get; set; }
    public Guid BillingGatewayId { get; set; }
    public BillingGateway Gateway { get; set; }
    public bool IsEnabled { get; set; } = true;
    public int SortOrder { get; set; }
}
```

Unique `(BillingRegionId, BillingGatewayId)`. Checkout and plan-price gateway picks must be a subset of the enabled set for that region.

## Seed (this step or step 03)

| Region | Currency | Countries | Gateways |
|--------|----------|-----------|----------|
| `us` | USD | US, CA | stripe |
| `me` | AED | AE, SA, QA | stripe |
| `sa` | PKR | PK | jazzcash, easypaisa, stripe |

## Acceptance criteria

- [x] Folder `src/Core/Domain/Entities/Billing/` with the four classes
- [x] `Currency` reuses `Suite360.Core.Domain.Constants.Currency`
- [x] No money fields on region/country/gateway beyond region's currency
- [x] No DbContext changes required in this step if step 02 owns the migration; otherwise include DbSets here with 02

## Notes

Free-text `Address.Country` and `Client.Country` stay as they are. Commercial attachment uses `BillingCountry`.
