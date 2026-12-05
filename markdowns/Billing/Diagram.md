# Billing — Diagram

## Architecture

```text
Plan catalog
  BillingPlan → BillingPlanFeature (Quantity, IsAdjustable)
             → BillingPlanLine
             → BillingPlanVersion → BillingPlanPrice

Pricing
  BillingPlanPrice → ExtraSeatAmount (users)
                   → BillingPlanPriceFeatureExtra (boards, projects, …)
                   → BillingPlanPriceGateway
  Published prices are immutable.

Plan create
  Saves plan, version, features, lines, prices, and gateway rows.
  Gateway rows stay Pending. No Stripe or Polar product is created.

Checkout
  Calculate the amount at billing time.
  Open an instant checkout for that amount.
  The user pays on the next page. Suite360 opens a new checkout each period.

External product linking (step 14, paused, last)
  Optional. Store ExternalProductId and ExternalPriceId only if a later checkout must reuse a gateway product.

Subscription
  TenantSubscription → BillingPlanVersionId + BillingPlanPriceId
  One current; history retained.

Feature adjustments (step 11)
  TenantFeatureAdjustment → BillingFeatureId (users | boards | projects | …)
  Seat = users feature; each entity counts as 1

Plan changes (step 12)
  TenantSubscriptionChange → unused credit + new prorated amount
  Activate new subscription only after Paid

Invoicing
  BillingInvoice → BillingInvoiceLine → BillingPayment

Enforcement
  Entitlements → purchasedLimit(feature) → liveCount(feature) → API
```

## Class relationships

```text
BillingFeature                     users, boards, projects, leaves, …
        │
BillingPlan
        ├── BillingPlanFeature     Quantity + IsAdjustable
        └── BillingPlanVersion
              └── BillingPlanPrice
              ExtraSeatAmount      (users extras)
              PriceFeatureExtra    (other quota extras)

TenantSubscription
        └── TenantFeatureAdjustment
              BillingFeatureId + Quantity + snapshots + Status
```

## Limits (counter = 1)

```text
users:    limit = IncludedSeats + Active adjustments(users)
boards:   limit = PlanFeature.Quantity + Active adjustments(boards)
projects: limit = PlanFeature.Quantity + Active adjustments(projects)

create user/board/project allowed iff liveCount + 1 ≤ limit
```

## November / December (users example)

```text
November: buy 5 users prorated → invoice 500 → Paid → capacity +5
December renewal: bundle + FullPeriodAmount for Active user adjustments
```

## Mid-cycle upgrade (step 12)

```text
UnusedCredit / NewProrated / AmountPayable → pay → flip IsCurrent
Copy Active TenantFeatureAdjustment rows onto new subscription
```
