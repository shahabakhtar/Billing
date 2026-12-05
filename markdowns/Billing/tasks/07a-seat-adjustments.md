# 07a — Seat adjustments (mid-cycle + capacity)

**Status:** Not started  
**Depends on:** 01, 04, 05  
**Blocks:** 08, 10, 11

## Goal

Support buying extra seats mid-period with proration, activate capacity only after payment, and include those seats as full-period lines on the next renewal.

## Purchased seat capacity

```text
capacity = BillingPlanVersion.IncludedSeats
         + SUM(TenantSeatAdjustment.Quantity)
             where Status = Active
             and EffectiveFrom <= now
             and (EffectiveTo is null or EffectiveTo > now)
```

Enforcement (create user): `activeUserCount + 1 ≤ capacity`.

`PendingPayment` adjustments do **not** count.

## Mid-cycle purchase flow (November)

Given: subscription on bundle **PKR 6,000**, `ExtraSeatAmount = 200`, `IncludedSeats = 30`, period in progress.

1. Tenant requests **5** additional seats.
2. Validate `IncludedSeats + currentActiveExtras + 5` ≤ max seats (`IncludedSeats + AdditionalSeats` when capped).
3. Snapshot `UnitPriceSnapshot = subscription.BillingPlanPrice.ExtraSeatAmount` (200). Do not use a newer catalog price.
4. `FullPeriodAmount = 5 × 200 = 1000`.
5. `ProrationFactor = remainingDays / daysInPeriod` (example 0.5) → `ChargedAmount = 500`.
6. Insert `TenantSeatAdjustment` with `Status = PendingPayment`.
7. Create `BillingInvoice` `Kind = MidCycleSeatPurchase`, line "5 additional seats (prorated)", total **500**.
8. On payment **Succeeded**: set adjustment `Status = Active`, link `BillingInvoiceId`, set `PaidAt` on invoice.
9. Capacity becomes **35**. API allows users up to 35.

## December renewal flow

1. Build renewal invoice for the current subscription.
2. Line 1: Original bundle → **PKR 6,000** (`BillingPlanPrice.Amount`).
3. Line 2: For each Active adjustment (or consolidated): **5 additional seats (full month)** → **PKR 1,000**.
4. Total **PKR 7,000**.
5. Do not re-prorate active extras on renewal unless the adjustment was canceled.

## Cancel / reduce seats

- Canceling an Active adjustment mid-period: set `Status = Canceled`, `EffectiveTo = now`. Capacity drops immediately for **new** users; do not delete existing users (same rule as plan downgrade).
- Optional credit invoice is out of scope for v1 unless product requires it.

## Acceptance criteria

- [ ] November scenario: mid-cycle invoice **500**; after Paid, capacity **35**
- [ ] PendingPayment does not increase capacity
- [ ] December renewal invoice: **6000 + 1000 = 7000**
- [ ] Unit price snapshot comes from the subscription's assigned price, not latest catalog
- [ ] Create user blocked when `activeUsers >= capacity`
- [ ] Create user allowed after mid-cycle payment activates seats

## Notes

See [Plan.md](../Plan.md) §2 (mid-cycle) and §3 (architecture). Invoice generation details also in [10-payments.md](./10-payments.md).
