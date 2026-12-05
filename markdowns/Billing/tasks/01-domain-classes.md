# 01 — Domain classes and enums

**Status:** Partial  
**Depends on:** 00  
**Blocks:** 02

Catalog classes are in `src/Core/Domain/Entities/Billing/`. Features sit on `BillingPlanVersion`. Lines sit on `BillingPlan`. Seat counts sit on the `users` `BillingPlanFeature` row (`Quantity`, `MaxAdditionalQuantity`), not on version columns. Tenant classes are not added.

## Goal

Add plan, **plan version**, feature, price, listing, and tenant billing classes under `src/Core/Domain/Entities/Billing/`.

Catalog classes implement `IEntity` only. Tenant classes implement `IEntity` and `ITenant`.

**No feature unit prices.** Money exists only on `BillingPlanPrice`. Seats/features live on `BillingPlanVersion`. Subscriptions store `BillingPlanVersionId`.

## Enums — `BillingEnums.cs`

```csharp
public enum BillingFeatureKind { Boolean = 0, Quota = 1, Metered = 2 }
public enum SeatBillingModel { PerSeat = 0, SeatBundle = 1 }
public enum BillingInterval { Monthly = 0, Quarterly = 1, Yearly = 2 }
public enum BillingPlanVersionStatus { Draft = 0, Published = 1, Retired = 2 }
public enum SubscriptionStatus
{
    Trialing = 0,
    Active = 1,
    PastDue = 2,
    Canceled = 3,
    Superseded = 4,  // replaced by a newer subscription; never IsCurrent
    Pending = 5      // upgrade target awaiting payment; never IsCurrent; grants nothing
}
public enum FeatureAdjustmentStatus
{
    PendingPayment = 0,  // mid-cycle invoice not paid yet — does not increase purchased limit
    Active = 1,          // counts toward purchased limit for that feature
    Canceled = 2
}
public enum InvoiceKind { Renewal = 0, MidCycleSeatPurchase = 1, PlanUpgrade = 2, OneOff = 3 }
public enum InvoiceLineType
{
    BasePlan = 0,
    ExtraQuota = 1,      // extra users, boards, projects, …
    UpgradeNewProrated = 2,
    UpgradeCredit = 3,
    CarryoverCredit = 4,
    Tax = 5,
    Other = 6
}
public enum InvoiceStatus { Draft = 0, Open = 1, Paid = 2, Void = 3, Uncollectible = 4 }
public enum PaymentStatus { Pending = 0, Succeeded = 1, Failed = 2, Refunded = 3 }
public enum SubscriptionChangeType { Upgrade = 0, DowngradeScheduled = 1 }
public enum SubscriptionChangeStatus { PendingPayment = 0, Completed = 1, Failed = 2, Canceled = 3 }
```

## Product catalog

### `BillingFeature.cs`

```csharp
public class BillingFeature : IEntity
{
    public Guid Id { get; set; }
    public string Code { get; set; }           // "users", "boards", "leaves"
    public string Name { get; set; }
    public string Description { get; set; }
    public BillingFeatureKind Kind { get; set; }
    public string UnitLabel { get; set; }      // "users", "projects", "module", "MB"
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}
```

Unique `Code`. No `DefaultUnitPrice`. Quantities on a **version** are absolute limits (e.g. boards = 100).

### `BillingPlan.cs`

Stable product identity only. No seats, features, or prices on this row.

```csharp
public class BillingPlan : IEntity
{
    public Guid Id { get; set; }
    public string Code { get; set; }           // "professional"
    public string Name { get; set; }
    public string Description { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsPublic { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public List<BillingPlanVersion> Versions { get; set; } = new();
}
```

### `BillingPlanVersion.cs`

Immutable once **Published**. New seat/feature shape = new version.

```csharp
public class BillingPlanVersion : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanId { get; set; }
    public BillingPlan Plan { get; set; }

    public int VersionNumber { get; set; }     // 1, 2, 3…
    public BillingPlanVersionStatus Status { get; set; }
    /// <summary>At most one true per BillingPlan. New subscriptions use this version.</summary>
    public bool IsCurrent { get; set; }

    public SeatBillingModel SeatBillingModel { get; set; }
    public int IncludedSeats { get; set; }
    public int MinimumSeats { get; set; }
    public int? AdditionalSeats { get; set; }  // null = unlimited extras, 0 = none
    public int TrialDays { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? PublishedAt { get; set; }
    public Guid? ReplacedVersionId { get; set; }
    public BillingPlanVersion ReplacedVersion { get; set; }

    public List<BillingPlanFeature> Features { get; set; } = new();
    public List<BillingPlanPrice> Prices { get; set; } = new();
    public List<BillingPlanLine> Lines { get; set; } = new();

    public byte[] RowVersion { get; set; }
}
```

Rules: `MinimumSeats` ≤ `IncludedSeats`. Unique `(BillingPlanId, VersionNumber)`. Filtered unique: one `IsCurrent` per `BillingPlanId`. Publishing Version 2 sets Version 1 `IsCurrent = false` but leaves it `Published` (or `Retired`) for existing subscriptions.

**Do not** mutate seats/features on a Published version. Clone to a Draft, edit, then Publish. `RowVersion` guards publish races.

### `BillingPlanFeature.cs`

```csharp
public class BillingPlanFeature : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanVersionId { get; set; }
    public BillingPlanVersion Version { get; set; }
    public Guid BillingFeatureId { get; set; }
    public BillingFeature Feature { get; set; }

    public bool IsEnabled { get; set; }
    public int? Quantity { get; set; }            // base quota (boards=100, projects=50); null for boolean
    public bool IsAdjustable { get; set; }        // tenant may buy more units mid-cycle / on renewal
    /// <summary>Extra unit list price hint; regional amount at sale comes from BillingPlanPrice (users → ExtraSeatAmount) or BillingPlanPriceFeatureExtra.</summary>
    public decimal? ExtraUnitAmount { get; set; }
}
```

Unique `(BillingPlanVersionId, BillingFeatureId)`.  
**`users` (seats):** base limit is version `IncludedSeats`, not this `Quantity` (keep a mirror row optional). Counter = **1 per user**.  
**`boards` / `projects`:** base = `Quantity`; each board/project counts as **1**. If `IsAdjustable`, tenant can buy more via `TenantFeatureAdjustment`.

### `BillingPlanPrice.cs`

```csharp
public class BillingPlanPrice : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanVersionId { get; set; }
    public BillingPlanVersion Version { get; set; }
    public Guid BillingRegionId { get; set; }
    public BillingRegion Region { get; set; }

    public BillingInterval Interval { get; set; }
    /// <summary>Copied from Region.Currency at insert. Never updated if the region later changes.</summary>
    public Currency Currency { get; set; }
    public decimal Amount { get; set; }
    public decimal? ExtraSeatAmount { get; set; }

    public bool IsActive { get; set; } = true;
    public bool IsFeatured { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeactivatedAt { get; set; }
    public Guid? ReplacedPriceId { get; set; }
    public BillingPlanPrice ReplacedPrice { get; set; }

    public List<BillingPlanPriceGateway> Gateways { get; set; } = new();
}
```

At insert, set `Currency = Region.Currency` and never rewrite it. Prefer also treating a region's currency as immutable after any price references it. At most one **active** price per `(BillingPlanVersionId, BillingRegionId, Interval)`.

`ExtraSeatAmount` = extra unit price for feature **`users`**. For other adjustable features (`boards`, `projects`), store per-price extras:

```csharp
public class BillingPlanPriceFeatureExtra : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanPriceId { get; set; }
    public Guid BillingFeatureId { get; set; }   // boards, projects, …
    public decimal ExtraUnitAmount { get; set; }
}
```

Unique `(BillingPlanPriceId, BillingFeatureId)`. Adjustment purchase snapshots that unit price.

Price immutability (deactivate + insert) is unchanged — see [Plan.md](../Plan.md) §6. New subscriptions: current plan version + latest active price on that version.

### `BillingPlanPriceGateway.cs`

```csharp
public class BillingPlanPriceGateway : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanPriceId { get; set; }
    public BillingPlanPrice Price { get; set; }
    public Guid BillingGatewayId { get; set; }
    public BillingGateway Gateway { get; set; }
}
```

Gateway must be enabled on the price's region (`BillingRegionGateway`).

### `BillingPlanLine.cs`

```csharp
public class BillingPlanLine : IEntity
{
    public Guid Id { get; set; }
    public Guid BillingPlanVersionId { get; set; }
    public BillingPlanVersion Version { get; set; }
    public int SortOrder { get; set; }
    public string Text { get; set; }
    public bool IsHighlighted { get; set; }
}
```

Display only. Not used by `EntitlementService`.

## Per tenant

### `TenantSubscription.cs`

Many rows per tenant over time. Exactly one with `IsCurrent = true`.

**Required:** `BillingPlanVersionId` (entitlements) and `BillingPlanPriceId` (money). Price must belong to that version.

```csharp
public class TenantSubscription : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }

    public Guid BillingPlanVersionId { get; set; }
    public BillingPlanVersion BillingPlanVersion { get; set; }

    public Guid BillingPlanPriceId { get; set; }
    public BillingPlanPrice BillingPlanPrice { get; set; }

    public Guid? BillingCountryId { get; set; }
    public BillingCountry BillingCountry { get; set; }

    public bool IsCurrent { get; set; }
    public SubscriptionStatus Status { get; set; }
    /// <summary>Seats covered by the base agreement for this period (often IncludedSeats). Extra seats live on TenantSeatAdjustment.</summary>
    public int BilledSeats { get; set; }

    public DateTime StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }

    public DateTime CurrentPeriodStart { get; set; }
    public DateTime CurrentPeriodEnd { get; set; }
    public DateTime? TrialEndsAt { get; set; }
    public DateTime? CanceledAt { get; set; }
    public bool CancelAtPeriodEnd { get; set; }

    public Guid? ReplacedSubscriptionId { get; set; }
    public TenantSubscription ReplacedSubscription { get; set; }

    public string? ExternalCustomerId { get; set; }
    public string? ExternalSubscriptionId { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public List<TenantFeatureAdjustment> FeatureAdjustments { get; set; } = new();
    public List<BillingInvoice> Invoices { get; set; } = new();

    public byte[] RowVersion { get; set; }
}
```

Optional denormalized `BillingPlanId` for reporting is allowed if kept in sync with `BillingPlanVersion.BillingPlanId`. Prefer navigating via the version.

`Status = Pending`: unpaid upgrade target (step 12). Never `IsCurrent`. Grants no entitlements. Do **not** use `Trialing` for that case — `Trialing` can grant access.

**Plan / version / price change (same transaction after Paid):**

1. Load current subscription (`IsCurrent == true`).
2. Set `IsCurrent = false`, `Status = Superseded`, `EndedAt = utcNow`.
3. Activate target row: `IsCurrent = true`, `Status = Active` (was `Pending`), `ReplacedSubscriptionId = old.Id`.
4. Never rewrite the old row's version or price ids. Never move tenants when a new plan version is published or a catalog price is updated.
5. **Copy Active feature adjustments** onto the new subscription (see `TenantFeatureAdjustment` notes).


### `TenantFeatureAdjustment.cs`

Extra **quota units** for one feature on one subscription.  
**Seat = feature `users`** (each user counts as 1). Same class also covers adjustable `boards`, `projects`, etc.

Mid-cycle purchases use a prorated `ChargedAmount`. Renewal lines use `FullPeriodAmount`.

```csharp
public class TenantFeatureAdjustment : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid TenantSubscriptionId { get; set; }
    public TenantSubscription Subscription { get; set; }

    public Guid BillingFeatureId { get; set; }        // users | boards | projects | …
    public BillingFeature Feature { get; set; }

    public int Quantity { get; set; }                 // must be > 0; each unit = 1 counted entity
    public decimal UnitPriceSnapshot { get; set; }    // ExtraSeatAmount (users) or price-feature extra
    public decimal FullPeriodAmount { get; set; }     // Quantity × UnitPriceSnapshot
    /// <summary>Mid-cycle prorated charge only. Renewal lines use FullPeriodAmount.</summary>
    public decimal ChargedAmount { get; set; }

    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public int? PeriodDays { get; set; }
    public int? RemainingDays { get; set; }
    public decimal? ProrationFactor { get; set; }

    public FeatureAdjustmentStatus Status { get; set; }
    public Guid? BillingInvoiceId { get; set; }
    public Guid BillingPlanPriceId { get; set; }
    public BillingPlanPrice BillingPlanPrice { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? CanceledAt { get; set; }
    public byte[] RowVersion { get; set; }
}
```

Invariant: `Quantity > 0`. Feature must be Quota + `IsAdjustable` on the subscribed version.

**Purchased limit:**

```text
users:    IncludedSeats + sum(Active adjustments where feature = users)
boards:   PlanFeature.Quantity + sum(Active adjustments where feature = boards)
projects: PlanFeature.Quantity + sum(Active adjustments where feature = projects)
```

**Upgrade:** copy each Active adjustment onto the new subscription (same feature, quantity, snapshots). Capacity uses **current** subscription only.

**November (users):** qty=5, unit=200, full=1000, charged=500 → Paid → +5 user capacity. Step **11**.  
Same pattern for boards/projects with that feature’s extra unit price.

### `TenantSubscriptionChange.cs`

Pending mid-cycle **upgrade** (or scheduled downgrade). Full workflow in step **12**. New subscription becomes `IsCurrent` only after upgrade invoice is Paid.

```csharp
public class TenantSubscriptionChange : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid FromSubscriptionId { get; set; }
    public Guid? ToSubscriptionId { get; set; }
    public Guid TargetPlanVersionId { get; set; }
    public Guid TargetPlanPriceId { get; set; }

    public SubscriptionChangeType ChangeType { get; set; }
    public SubscriptionChangeStatus Status { get; set; }

    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public int RemainingDays { get; set; }
    public int TotalPeriodDays { get; set; }

    public decimal CurrentPlanPriceSnapshot { get; set; }
    public decimal NewPlanPriceSnapshot { get; set; }
    public decimal UnusedCredit { get; set; }
    public decimal NewPlanProratedAmount { get; set; }
    public decimal AmountPayable { get; set; }
    public Currency Currency { get; set; }

    public Guid? BillingInvoiceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public byte[] RowVersion { get; set; }
}
```

Target subscription (if pre-created) uses `Status = Pending` until Paid — never `Trialing`.

### `TenantFeatureOverride.cs`

```csharp
public class TenantFeatureOverride : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid BillingFeatureId { get; set; }
    public BillingFeature BillingFeature { get; set; }
    public int ExtraQuantity { get; set; }
    public DateTime? EndsAt { get; set; }
}
```

### `UsageCounter.cs`

```csharp
public class UsageCounter : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string FeatureCode { get; set; }
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public decimal Used { get; set; }
}
```

### `BillingInvoice.cs` / `BillingInvoiceLine.cs` / `BillingPayment.cs`

Reprint must use **columns on the invoice**, not live catalog data. Snapshot plan/version/region/interval/seats/amounts at issue time.

```csharp
public class BillingInvoice : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid TenantSubscriptionId { get; set; }
    public Guid BillingPlanVersionId { get; set; }
    public Guid BillingPlanPriceId { get; set; }

    public string Number { get; set; }
    /// <summary>Renewal | MidCycleSeatPurchase | PlanUpgrade | OneOff</summary>
    public InvoiceKind Kind { get; set; }
    public InvoiceStatus Status { get; set; }
    public Currency Currency { get; set; }

    public string PlanNameSnapshot { get; set; }
    public int VersionNumberSnapshot { get; set; }
    public string RegionCodeSnapshot { get; set; }
    public BillingInterval IntervalSnapshot { get; set; }
    public SeatBillingModel SeatBillingModelSnapshot { get; set; }
    public int BilledSeatsSnapshot { get; set; }
    public decimal BaseAmount { get; set; }
    public decimal? ExtraSeatAmountSnapshot { get; set; }
    public int ExtraSeatCount { get; set; }           // users extras at issue (convenience); other extras on lines

    public decimal Subtotal { get; set; }
    public decimal TaxAmount { get; set; }
    public string? TaxLabel { get; set; }
    public decimal Total { get; set; }

    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public DateTime IssuedAt { get; set; }
    public DateTime? DueAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public string ExternalInvoiceId { get; set; }

    public List<BillingInvoiceLine> Lines { get; set; } = new();
    public byte[] RowVersion { get; set; }
}

public class BillingInvoiceLine : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid BillingInvoiceId { get; set; }
    public InvoiceLineType LineType { get; set; }
    public string? Description { get; set; }
    public int Quantity { get; set; }
    public decimal UnitAmount { get; set; }
    public decimal LineTotal { get; set; }
    public Guid? TenantFeatureAdjustmentId { get; set; }
}

public class BillingPayment : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid BillingInvoiceId { get; set; }
    public Guid? BillingGatewayId { get; set; }
    public decimal Amount { get; set; }
    public Currency Currency { get; set; }
    public PaymentStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public string? FailureReason { get; set; }
    public string? ExternalPaymentId { get; set; }
}
```

Upgrade invoices use `LineType.UpgradeNewProrated` (+) and `UpgradeCredit` (−). Mid-cycle / renewal quota extras use `ExtraQuota` linked to `TenantFeatureAdjustmentId` (users, boards, projects, …).

### `BillingWebhookEvent.cs`

Not `ITenant` — the payload may arrive before tenant resolution. Unique `(GatewayCode, ExternalEventId)` for idempotency (step 10).

```csharp
public class BillingWebhookEvent : IEntity
{
    public Guid Id { get; set; }
    public string GatewayCode { get; set; }
    public string ExternalEventId { get; set; }
    public string EventType { get; set; }
    public Guid? BillingInvoiceId { get; set; }
    public DateTime ReceivedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public string? Error { get; set; }
}
```

## Acceptance criteria

- [ ] All classes above under `Entities/Billing/`
- [ ] No `DefaultUnitPrice` / `BillingFeaturePrice` / plan-feature money fields
- [ ] Seat fields and features live on `BillingPlanVersion`, not on `BillingPlan`
- [ ] `TenantSubscription` has required `BillingPlanVersionId` and `BillingPlanPriceId`
- [ ] `SubscriptionStatus.Pending` exists; upgrade targets never use `Trialing` for unpaid rows
- [ ] `TenantFeatureAdjustment`: `BillingFeatureId` + required `BillingPlanPriceId`, `Quantity > 0`; seats = `users`; boards/projects adjustable the same way; copy-on-upgrade noted
- [ ] `BillingPlanPrice.Currency` snapshotted at insert
- [ ] `BillingInvoice` has commercial snapshot fields + `Kind` (Renewal | MidCycleSeatPurchase | PlanUpgrade | OneOff)
- [ ] `BillingInvoiceLine` has `InvoiceLineType` (+ optional `TenantSeatAdjustmentId`)
- [ ] `RowVersion` on version, subscription, seat adjustment, subscription change, invoice
- [ ] `BillingWebhookEvent` with unique external event id
- [ ] `TenantSubscriptionChange` stores upgrade credit math and PendingPayment status
- [ ] Tenant-owned classes implement `ITenant` (webhook event does not)
- [ ] No DbContext changes in this step

## Notes

Class shapes here are the contract for later steps. EF indexes/concurrency tokens are step 02.
