# 12 — Mid-cycle plan upgrade & proration

**Status:** Not started  
**Depends on:** 04, 08, 10, 11  
**Blocks:** 13

## Objective

Allow a tenant to **upgrade** its subscription during an active billing period without losing the unused value of its existing subscription.

The upgraded subscription must become **current only after** the upgrade invoice is successfully paid. Failed payment leaves the existing subscription active.

Mid-cycle **downgrades** are scheduled for the **next renewal** by default (no immediate credit payout in v1).

## 12.1 Upgrade calculation

```text
RemainingDays = PeriodEnd − UpgradeDate
TotalPeriodDays = PeriodEnd − PeriodStart

UnusedCredit =
    CurrentPlanPrice × RemainingDays / TotalPeriodDays

NewPlanProratedAmount =
    NewPlanPrice × RemainingDays / TotalPeriodDays

AmountPayable =
    NewPlanProratedAmount − UnusedCredit
```

Use the **assigned** `BillingPlanPrice.Amount` on the current subscription for `CurrentPlanPrice` (agreed price, even if inactive in catalog). Use the **applicable regional active price** (or explicitly chosen price) for the **new** plan version as `NewPlanPrice`. Apply **currency-specific rounding** consistently to credit, prorated charge, and payable.

### Worked example

| Description | Amount |
|-------------|--------|
| Current monthly plan | $10 |
| New monthly plan | $20 |
| Billing period | 30 days |
| Days already used | 15 |
| Remaining days | 15 |
| Current plan unused credit | $5 |
| New plan prorated cost | $10 |
| **Amount payable now** | **$5** |
| Next month's full charge | $20 |

```text
UnusedCredit = 10 × 15/30 = 5
NewPlanProratedAmount = 20 × 15/30 = 10
AmountPayable = 10 − 5 = 5
```

Keep the **same** `CurrentPeriodEnd` after upgrade. Next renewal invoices the **full** new plan price ($20), plus any active seat adjustments.

## 12.2 Upgrade workflow

1. Tenant selects a higher plan (current plan version’s current-for-sale version, or an allowed target version).
2. System validates current subscription (`IsCurrent`, Active/Trialing) and new plan/version/price for the tenant’s region + interval.
3. Calculate unused credit from the existing subscription (same period boundaries).
4. Calculate the new plan’s prorated cost for remaining days.
5. Generate an **upgrade invoice** with separate positive and negative lines (audit):
   - Positive: “New plan (prorated)” → `NewPlanProratedAmount`
   - Negative: “Unused credit — previous plan” → `−UnusedCredit`
   - Invoice total → `AmountPayable`
6. Persist a pending change record (see below). **Do not** set the new subscription `IsCurrent` yet.
7. Tenant completes payment (step 10).
8. On **successful payment**: activate the new subscription (`IsCurrent = true`).
9. Close the previous subscription as `Superseded` (`IsCurrent = false`, `EndedAt = upgrade time`).
10. Preserve the **original** billing period end date on the new row (`CurrentPeriodEnd` unchanged).
11. At the next renewal, charge the **full** price of the new plan.

## 12.3 Domain support

Add (or confirm in step 01 if already sketched):

### `TenantSubscriptionChange` (recommended)

```csharp
public class TenantSubscriptionChange : IEntity, ITenant
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid FromSubscriptionId { get; set; }
    public Guid? ToSubscriptionId { get; set; }       // created Pending, activated on pay
    public Guid TargetPlanVersionId { get; set; }
    public Guid TargetPlanPriceId { get; set; }

    public SubscriptionChangeType ChangeType { get; set; }  // Upgrade, DowngradeScheduled
    public SubscriptionChangeStatus Status { get; set; }    // PendingPayment, Completed, Failed, Canceled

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
}
```

```csharp
public enum SubscriptionChangeType { Upgrade = 0, DowngradeScheduled = 1 }
public enum SubscriptionChangeStatus { PendingPayment = 0, Completed = 1, Failed = 2, Canceled = 3 }
```

Extend `InvoiceKind` with `PlanUpgrade`.

**On create upgrade:** insert the **new** `TenantSubscription` with `IsCurrent = false` and `Status = Pending` (never `Trialing` — that can grant access), linked as `ToSubscriptionId`. Prefer creating this row up front so invoice FKs are stable. On Paid: set target `Active` + `IsCurrent`, old `Superseded`. **Copy Active `TenantSeatAdjustment` rows** onto the new subscription (step 11 / domain notes).

## 12.4 Important business rules

- Do not modify published `BillingPlanPrice` records.
- Do not overwrite existing subscription history.
- The new plan must use its applicable **regional** price.
- Keep the original **renewal date** (`CurrentPeriodEnd`) after an upgrade.
- Do **not** activate the upgraded subscription before successful payment.
- Failed payments must leave the existing subscription active.
- Calculate credit and charges using the **same** billing-period boundaries.
- Apply currency-specific rounding.
- Preserve all calculation details on the invoice (and on `TenantSubscriptionChange`) for auditing.
- Downgrades are scheduled for the next renewal by default (create `DowngradeScheduled` change; apply at period end via job or renewal builder).
- Duplicate payment webhooks must not activate the upgrade twice (idempotent on invoice/event id + change status).

## 12.5 Integration with seat adjustments (step 11)

When upgrade includes a seat quantity change:

1. Compute plan upgrade payable as above.
2. Optionally create `TenantSeatAdjustment` rows on the **target** subscription (PendingPayment) with proration for remaining days, or fold seat delta into the same upgrade invoice as extra lines.
3. One payment can settle both; on Paid, activate subscription change **and** seat adjustments together.
4. Keep responsibilities modular: pricing math in 04, seats in 11, payment in 10, orchestration in **this** step.

## 12.6 Acceptance criteria

- [ ] A tenant can upgrade during an active monthly subscription
- [ ] Unused value of the old plan is correctly credited
- [ ] Remaining-period cost of the new plan is correctly calculated
- [ ] Only the difference is charged immediately (example: **$5**)
- [ ] New plan becomes current **only after** successful payment
- [ ] Failed payment leaves the old subscription current
- [ ] Original `CurrentPeriodEnd` preserved after upgrade
- [ ] Next renewal charges the **full** new plan price ($20 in the example)
- [ ] Duplicate Paid webhooks cannot activate the upgrade twice
- [ ] Existing subscription and invoice history remains unchanged (old row `Superseded`, not deleted)
- [ ] Downgrade request schedules for next renewal and does not cut entitlements mid-cycle by default
- [ ] Upgrade + seat change can be settled on one invoice when requested

## Notes

Depends on **04** (proration helpers), **08** (tenant APIs), **10** (invoices/webhooks), and **11** (seats when combined). Frontend UX is step **13**.
