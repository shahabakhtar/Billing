# 10 — Invoices, payments, and webhooks

**Status:** Not started  
**Depends on:** 08, 09  
**Blocks:** 11, 12, 13

## Goal

Turn subscriptions and mid-cycle purchases into invoices and payments. Entitlements stay in this database. The gateway collects the money.

Do not start until steps 00–06 are in use. Plans can be assigned by hand without this step. **Seat purchases (11) and plan upgrades (12) depend on this step** so activation can wait for Paid.

## Invoice creation

### Renewal (`InvoiceKind.Renewal`) — e.g. December

1. Load the **current** subscription and **`subscription.BillingPlanPrice`** (by id — not latest catalog).
2. Line: original bundle → `Amount` (**PKR 6,000**).
3. Lines: each **Active** `TenantSeatAdjustment` → full-period amount (**5 × 200 = PKR 1,000**).
4. Total example: **PKR 7,000**. Set `Kind = Renewal`.
5. Currency from region; gateways from the assigned price; snapshot amounts onto lines.

### Mid-cycle seat purchase (`InvoiceKind.MidCycleSeatPurchase`) — step 11

Created with `TenantSeatAdjustment` in `PendingPayment`. Line: prorated extras (e.g. **PKR 500**). On Paid → activate seats; do not roll period.

### Plan upgrade (`InvoiceKind.PlanUpgrade`) — step 12

Separate lines for audit:

| Line | Amount (example) |
|------|------------------|
| New plan (prorated) | +$10 |
| Unused credit — previous plan | −$5 |
| **Total payable** | **$5** |

On Paid → complete `TenantSubscriptionChange`, set new subscription `IsCurrent`, old → `Superseded`. Preserve `CurrentPeriodEnd`. Failed → old subscription stays current.

**Existing tenant catalog reprice** only via explicit flows (09/12) — never because `UpdatePrice` ran.

## Provider / gateway

Checkout is instant, and it uses only the gateways linked on that plan price. Calculate the amount in Suite360 (plan price, seats, extras, proration). Stripe or Polar, when the price includes them, opens a checkout for that amount and the user fills payment details on the gateway page. Cash, when the price includes it, does not redirect. A price with Cash linked does not also need Stripe or Polar. Do not create a product in Stripe or Polar when the plan is saved. Renewals calculate again and open a new checkout for a card gateway. External product linking is paused in [14-external-product-linking.md](./14-external-product-linking.md). The plan-must-support-the-gateway rule is recorded in [15-organization-creation.md](./15-organization-creation.md).

Keep the checkout and payment ids on `TenantSubscription` and `BillingInvoice` / `BillingPayment`.

Webhook endpoint, signature verified, event id stored for idempotency:

| Event | Local change |
|-------|----------------|
| Paid (renewal) | Invoice `Paid`, subscription `Active`, period rolled forward |
| Paid (mid-cycle seats) | Adjustment → `Active`. Do not roll period. |
| Paid (plan upgrade) | Change → `Completed`; flip `IsCurrent` to new sub; old `Superseded`. Do not change period end. |
| Failed (renewal) | Subscription `PastDue` |
| Failed (mid-cycle / upgrade) | Pending entities unchanged; current subscription unchanged |

Browser success pages do not activate access. Only the verified webhook does. Duplicate events must not double-activate seats or upgrades.

## Sweep job

Daily Hangfire job: **current** subscriptions with `CurrentPeriodEnd` in the past and no paid invoice for the new period → `PastDue`, then `Canceled` after grace days. Apply **scheduled downgrades** due at period end (step 12).

Do not revive or rewrite `Superseded` rows in the sweep.

## Acceptance criteria

- [ ] December renewal: **6000 + 1000 = 7000**
- [ ] November mid-cycle seats: **500**; Paid activates seats
- [ ] Plan upgrade invoice: +prorated new, −unused credit; total = difference
- [ ] Upgrade Paid flips current subscription once; duplicate webhook is no-op
- [ ] Upgrade Failed leaves previous subscription current
- [ ] Repeated webhook does not double-apply any kind
- [ ] Sweep handles renewals and scheduled downgrades

## Notes

Seat purchase orchestration: [11-seat-adjustments.md](./11-seat-adjustments.md). Upgrade orchestration: [12-subscription-changes.md](./12-subscription-changes.md).
