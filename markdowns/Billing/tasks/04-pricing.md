# 04 — Seat and region pricing

**Status:** Not started  
**Depends on:** 01  
**Blocks:** 09, 10

## Goal

One place calculates what a tenant owes for a given `BillingPlanPrice` and seat count. Plan save validates seat fields. Invoice generation uses the same helper.

## Class

`Suite360.Application/Services/Billing/BillingPricing.cs`

```csharp
public static class BillingPricing
{
    public static int? MaxSeats(int includedSeats, int? additionalSeats)
        => additionalSeats is null ? null : includedSeats + additionalSeats.Value;

    public static decimal SeatTotal(
        SeatBillingModel model,
        decimal amount,
        decimal? extraSeatAmount,
        int includedSeats,
        int seats)
    {
        if (model == SeatBillingModel.PerSeat)
            return amount * seats;

        var extras = Math.Max(0, seats - includedSeats);
        var extraRate = extraSeatAmount ?? 0m;
        return amount + extras * extraRate;
    }

    public static decimal Prorate(decimal fullPeriodAmount, int remainingDays, int periodDays)
    {
        if (periodDays <= 0) return fullPeriodAmount;
        return fullPeriodAmount * remainingDays / periodDays;
    }

    /// <summary>Mid-cycle upgrade (step 12). Apply currency rounding at the call site.</summary>
    public static (decimal UnusedCredit, decimal NewPlanProrated, decimal AmountPayable)
        UpgradePayable(decimal currentPlanPrice, decimal newPlanPrice, int remainingDays, int totalPeriodDays)
    {
        var unused = Prorate(currentPlanPrice, remainingDays, totalPeriodDays);
        var next = Prorate(newPlanPrice, remainingDays, totalPeriodDays);
        var payable = next - unused;
        if (payable < 0) payable = 0; // v1: no cash refund on upgrade to cheaper mid-cycle
        return (unused, next, payable);
    }
}
```

Renewal total with explicit extras: `Amount + FullPeriodAmount` of active adjustments (or `SeatTotal` if `seats = IncludedSeats + extraQty`).

## Validation when saving a plan

1. `MinimumSeats` ≤ `IncludedSeats`.
2. `IncludedSeats` ≥ 1.
3. Bundle with `AdditionalSeats = 0` and no extras: `ExtraSeatAmount` must be null.
4. Bundle that allows extras: active prices that sell extras should set `ExtraSeatAmount`.
5. Boolean plan features: `Quantity` is null. Quota features: `Quantity` ≥ 0 when enabled.
6. Active `BillingPlanPrice` must have ≥ 1 gateway, each enabled on that region.
7. Currency is always `price.Region.Currency`.

## Published price changes

Commercial values on a published `BillingPlanPrice` are immutable.

```text
UpdatePrice(planVersionId, regionId, interval, newAmount, newExtraSeatAmount, gateways):
  1. Load active price for (planVersionId, regionId, interval). Fail if none.
  2. Reject any attempt to UPDATE Amount / ExtraSeatAmount / Interval / Region / gateways on that row.
  3. Set old.IsActive = false, old.DeactivatedAt = utcNow, clear IsFeatured if needed.
  4. Insert new BillingPlanPrice on the same planVersionId with new commercial values,
     IsActive = true, ReplacedPriceId = old.Id.
  5. Attach new BillingPlanPriceGateway rows.
  6. Do not rewrite TenantSubscription.BillingPlanPriceId or BillingPlanVersionId.
  7. Do not hard-delete old. Id must remain for subscriptions and invoices.
```

**Resolve version + price for a new subscription:**

```text
CurrentPlanVersion(planId) → IsCurrent = true
LatestActivePrice(planVersionId, regionId, interval) → IsActive = true
```

**Resolve price for billing / renewing an existing subscription (same commercial agreement):**

```text
subscription.BillingPlanPriceId
  → that row even if IsActive = false
  → period renewals keep this id unless an explicit price-change ran
```

**Explicit subscription price-change (only way an existing tenant moves to a new catalog price):**

```text
ChangeSubscriptionPrice(tenantId, newBillingPlanPriceId):  // or supersede subscription
  1. Must be an intentional API/operator (or renewal) action — never triggered by UpdatePrice
     or by publishing a new BillingPlanVersion.
  2. Validate new price belongs to the subscription's BillingPlanVersionId
     (or to the new version if also changing version).
  3. Supersede subscription with new BillingPlanPriceId (and BillingPlanVersionId if needed).
  4. Future invoices use the new price. Past invoices unchanged.
```

**Publish new plan version (seats/features):**

```text
PublishPlanVersion(planId, draftVersionId):
  1. Validate draft seats/features/prices.
  2. Set draft Status=Published, IsCurrent=true, PublishedAt=now.
  3. Clear IsCurrent on previous current version (do not delete it).
  4. Do not rewrite any TenantSubscription.BillingPlanVersionId.
```

### Scenario test — ABC Professional (price row, same plan version)

| Step | Expect |
|------|--------|
| ABC subscribes 1 Jan at PKR 5,000 | `BillingPlanVersionId` = PlanVersion 1; `BillingPlanPriceId` = Price A (5000) |
| Invoices Jan–Feb | Totals **5000** from Price A |
| Admin sets public price to PKR 6,000 on 1 Mar | Price A inactive; Price B (6000) active on the sale version |
| ABC after catalog change | Still PlanVersion 1 + Price A; next invoice **5000** |
| New customer after 1 Mar | Current PlanVersion + Price B; pays **6000** |
| Publish PlanVersion 2 (more seats) | ABC still on PlanVersion 1 until explicit change |

## Worked examples

**Bundle** — included 7, additional 5, amount 60, extra 8, seats 9:

```text
total = 60 + (9 − 7) × 8 = 76
max seats = 12
```

**Per seat** — amount 8, seats 10:

```text
total = 8 × 10 = 80
```

**Mid-cycle proration** — 5 seats × 200 = 1000 full; 15 of 30 days left:

```text
charged = Prorate(1000, 15, 30) = 500
```

**December renewal** — bundle 6000 + 5 extras full month 1000 = **7000**.

**Mid-cycle upgrade** — current 10, new 20, 15/30 days left:

```text
UnusedCredit = 5, NewProrated = 10, AmountPayable = 5
Next renewal full = 20
```

## Acceptance criteria

- [ ] `BillingPricing.SeatTotal` covers per seat and bundle
- [ ] Tests for the examples above, for seats == included, and for `ExtraSeatAmount` null
- [ ] Plan/price save rejects invalid seat and gateway combinations
- [ ] Updating a published price deactivates the old row and inserts a new one
- [ ] ABC scenario: catalog 5000 → 6000 leaves ABC on v1; new customers get v2
- [ ] Period renewal without explicit price-change keeps the same `BillingPlanPriceId`
- [ ] `UpdatePrice` (catalog) does not rewrite any `TenantSubscription.BillingPlanPriceId`
- [ ] Explicit subscription price-change is required to move ABC to v2
- [ ] New subscription resolution returns only `IsActive = true` prices
- [ ] Hard-delete of a referenced price is rejected
- [ ] Inactive price remains readable for invoice / subscription display
- [ ] `Prorate` matches the November 500 example
- [ ] Renewal math matches December 6000 + 1000
- [ ] `UpgradePayable(10, 20, 15, 30)` → credit 5, prorated 10, payable 5

## Notes

Feature quantities do not enter this calculation. Entitlements read version features; capacity uses included seats + active adjustments; invoices use the subscription price row + adjustment snapshots. Upgrade orchestration is step **12**.
