# 11 — Feature adjustments (seats / boards / projects)

**Status:** Not started  
**Depends on:** 04, 05, 08, 10  
**Blocks:** 12, 13

## Goal

**Seat = feature `users`.** Each user counts as **1**. The same mid-cycle buy model applies to other adjustable quotas (`boards`, `projects`, …): base quantity on the plan version + **`TenantFeatureAdjustment`** extras.

Activate the purchased limit **only after** the mid-cycle invoice is Paid. Renewal bills `FullPeriodAmount` for Active adjustments.

Placed **after payments (step 10)**.

## Purchased limit (per feature)

```text
base(users)    = BillingPlanVersion.IncludedSeats
base(boards)   = BillingPlanFeature.Quantity for boards
base(projects) = BillingPlanFeature.Quantity for projects

purchasedLimit(feature) =
    base(feature)
  + SUM(TenantFeatureAdjustment.Quantity)
        where BillingFeatureId = feature
          and Status = Active
          and effective now
          and on the current subscription
```

Enforcement: `liveCount(feature) + 1 ≤ purchasedLimit(feature)`  
(`PendingPayment` does not count.)

## Mid-cycle purchase (November — users example)

Bundle **6,000**, `ExtraSeatAmount = 200`, `IncludedSeats = 30`.

1. Request **5** more `users` (or boards/projects with that feature’s extra unit price).
2. Feature must be Quota + `IsAdjustable`; respect max cap when set.
3. Snapshot unit price: `users` → `BillingPlanPrice.ExtraSeatAmount`; else → `BillingPlanPriceFeatureExtra.ExtraUnitAmount`.
4. `FullPeriodAmount = 5 × unit`; `ChargedAmount = Prorate(...)`.
5. Insert `TenantFeatureAdjustment` (`BillingFeatureId`, `PendingPayment`).
6. Invoice `MidCycleSeatPurchase` (or generalize kind to mid-cycle quota) total **500**.
7. Paid → `Active` → users capacity **35**. Failed → unchanged.

## December renewal

Bundle + each Active adjustment’s **`FullPeriodAmount`** (users and any other feature extras).

## Upgrade (step 12)

Copy every Active `TenantFeatureAdjustment` onto the new subscription (same feature + quantity + snapshots).

## Acceptance criteria

- [ ] `users` extras: Nov **500** → Paid → +5 capacity
- [ ] `boards` / `projects` extras use the same class with `BillingFeatureId`
- [ ] Each create counts as **1** toward that feature’s limit
- [ ] PendingPayment ignored; Paid activates; renewal uses FullPeriodAmount
- [ ] Copy-on-upgrade keeps extras on the new current subscription

## Notes

Domain: `TenantFeatureAdjustment` in [01-domain-classes.md](./01-domain-classes.md). File name kept as `11-seat-adjustments` for build-order stability; treat as feature adjustments.
