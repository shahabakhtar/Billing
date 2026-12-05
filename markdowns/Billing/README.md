# Billing — Tracking Hub

Per-tenant billing for Suite360.

```text
Plan catalog     BillingPlan → BillingPlanFeature
                 BillingPlan → BillingPlanVersion → BillingPlanPrice
Pricing          BillingPlanPrice → BillingPlanPriceGateway   (immutable when published)
Subscription     TenantSubscription → VersionId + PriceId    (one current; history kept)
Feature adjustments TenantFeatureAdjustment → users/boards/projects/… (step 11)
Plan changes        TenantSubscriptionChange → upgrade credit math (step 12)
Invoicing           BillingInvoice → BillingInvoiceLine → BillingPayment
Enforcement         Entitlements → purchasedLimit(feature) → liveCount → API
```

- **Seat = `users` feature** (1 user = 1 unit). Same adjustment model for **boards**, **projects**, and other adjustable quotas.
- Mid-cycle **quota buy** (step 11): prorated invoice; limit rises after **Paid**.
- Mid-cycle **upgrades** (step 12): unused credit; new sub current only after **Paid**.
- Downgrades: next renewal by default. Catalog updates never auto-move tenants.
- Checkout calculates the price at billing time and opens an instant checkout. Plan create does not create a Stripe or Polar product.
- External product linking is paused and is the last step ([tasks/14-external-product-linking.md](./tasks/14-external-product-linking.md)).

## Files

| File | Purpose |
|------|---------|
| [Plan.md](./Plan.md) | Goals, architecture, build order |
| [Diagram.md](./Diagram.md) | Relationships and money flows |
| [Status.md](./Status.md) | Step tracker |
| [tasks/](./tasks/) | One file per step (`00`–`15`) |

## Build order (summary)

`00`…`09` catalog & APIs → **`15` organization creation** → **`10` instant checkout** → **`11` seats** → **`12` upgrades** → **`13` frontend** → **`14` external product linking (paused, last)**

## Status values

`Not started` · `In progress` · `Blocked` · `Done` · `Skipped`
