# Billing — Plan

Status: Draft  
Location: `src/Core/Domain/Entities/Billing/`

## 1. Objective

Sell Suite360 per tenant.

- Regions define currency. Countries attach to regions. Gateways are enabled per region.
- A **BillingPlan** is the named product (Professional). Each plan has one or more **BillingPlanVersion** rows.
- Features live on the **plan**. Seat billing model and trial days live on the **version**. Seats are billed **per seat** or as a **seat bundle**.
- `TenantSubscription` references **`BillingPlanVersionId`** (what they get) and **`BillingPlanPriceId`** (what they pay).
- Prices are per **version + region + interval**. Checkout uses the gateways on that price.
- Features belong to the **plan**, not a version. Creating a plan saves the plan, first version, features, lines, prices, and gateway rows.
- Checkout is an instant checkout. The amount is calculated at billing time and sent to Stripe or Polar for that payment. Plan create does not create a product there.
- External product linking is paused. It is the last step ([tasks/14-external-product-linking.md](./tasks/14-external-product-linking.md)). `ExternalProductId` and `ExternalPriceId` stay empty until then.
- Plan lines are presentable bullets on the version.
- The **current** subscription decides what the tenant may use. Older subscription rows stay for history.

## 2. Seats and adjustable quota features

**Seat = the `users` feature.** Each active user counts as **1** toward the limit (counter step = 1). Seats are special only because they also drive how the **plan price** is calculated (per seat vs seat bundle). Under the hood they are a **Quota** feature like boards and projects.

| Feature code | Kind | Base limit on the version | Counted as | Adjustable mid-cycle? |
|--------------|------|---------------------------|------------|------------------------|
| `users` (seats) | Quota | `IncludedSeats` / seat model on `BillingPlanVersion` | 1 per user | Yes |
| `boards` | Quota | `BillingPlanFeature.Quantity` | 1 per board | Yes, if `IsAdjustable` |
| `projects` | Quota | `BillingPlanFeature.Quantity` | 1 per project | Yes, if `IsAdjustable` |
| `leaves`, etc. | Boolean | on/off | n/a | No (toggle via plan version, not quantity buy) |
| `storage` | Metered | Quantity in MB | usage counter | Optional later |

```text
purchasedLimit(feature) =
    baseQuantity(feature)     // IncludedSeats for users; PlanFeature.Quantity otherwise
  + sum(Active TenantFeatureAdjustment.Quantity for that feature on the current subscription)

enforcement: liveCount(feature) + 1 ≤ purchasedLimit(feature)
```

### How the plan price uses seats (`users`)

| Model | How the bill is calculated |
|-------|----------------------------|
| **Per seat** | `Amount × billedSeats` each period. Billed seats ≥ `MinimumSeats`. |
| **Seat bundle** | `Amount` covers `IncludedSeats`. Extra **users** each cost `ExtraSeatAmount` (on `BillingPlanPrice`). |

```text
Per seat:     total = Amount × seats
Seat bundle:  total = Amount + max(0, seats − IncludedSeats) × ExtraSeatAmount
Max users:    IncludedSeats + AdditionalSeats   (when AdditionalSeats is set)
```

| Field | Rule |
|-------|------|
| `IncludedSeats` | Base `users` pack covered by the plan `Amount`. |
| `MinimumSeats` | ≤ `IncludedSeats`. |
| `AdditionalSeats` | Cap on extra users above included. `null` = no cap, `0` = none. |
| `TrialDays` | `0` = no trial. |

Boolean modules (leaves, reimbursements, …) never change `Amount`. Extra **quota** packs (more boards/projects) are sold via **`TenantFeatureAdjustment`**, not by rewriting the plan price.

### Mid-cycle feature adjustments and renewal

Tenants can buy **more units** of an adjustable quota feature mid-period (`users`, `boards`, `projects`, …). Stored as **`TenantFeatureAdjustment`** (feature + quantity + price snapshot + proration + status). Capacity rises only after the mid-cycle invoice is **Paid**.

Example for **users** (bundle **PKR 6,000**, extra user **PKR 200**/mo → 5 extras full month = **PKR 1,000**):

| Period | Lines | Invoice |
|--------|-------|---------|
| **November — mid-cycle** | Bundle already on file: **6,000**. Buy **5 users (prorated)**: **500**. | Mid-cycle invoice **500**. Paid → e.g. **35 users** capacity. |
| **December — renewal** | Bundle **6,000** + **5 users (full month) 1,000**. | Renewal **7,000**. |

Same flow for boards/projects: base from plan feature quantity; extra unit price from the price row’s feature-extra (or `ExtraSeatAmount` when feature is `users`). Snapshot the unit price onto the adjustment; do not use a newer catalog price later.

On renewal, bill `FullPeriodAmount` for each Active adjustment (any feature). On plan upgrade, **copy** Active adjustments onto the new subscription.

## 3. Architecture (summary)

```text
Plan catalog
  BillingPlan → BillingPlanVersion → BillingPlanFeature
                                  → BillingPlanLine

Pricing
  BillingPlanPrice → BillingPlanPriceGateway
  Published prices are immutable (deactivate + insert).

Subscription
  TenantSubscription → BillingPlanVersionId + BillingPlanPriceId
  One current subscription; historical subscriptions retained.

Feature adjustments (step 11)
  TenantFeatureAdjustment → feature (users/boards/projects/…), quantity, price snapshot, proration
  Mid-cycle buy → additional invoice; activate limit after Paid.
  Seat = users feature (counter = 1 per user).

Plan changes (step 12)
  TenantSubscriptionChange → unused credit + new prorated amount
  Upgrade invoice → activate new subscription only after Paid.
  Downgrades scheduled for next renewal by default.

Invoicing
  BillingInvoice → BillingInvoiceLine → BillingPayment
  Kinds: Renewal | MidCycleSeatPurchase | PlanUpgrade

Enforcement
  Entitlements (version features)
    → Purchased limit per quota feature (base + Active adjustments)
    → Live count (users / boards / projects / …)  // each entity = 1
    → API access (allow create only if count + 1 ≤ limit)
```

## 4. Plan versions (important)

```text
BillingPlan  (Professional)
    │
    ├── Version 1 (Published)
    │     ├── Seat configuration
    │     ├── Plan features
    │     ├── Plan lines
    │     └── Prices (region / interval)
    │
    └── Version 2 (Published, current for sale)
          ├── Seat configuration
          ├── Plan features
          ├── Plan lines
          └── Prices
```

| Rule | Detail |
|------|--------|
| Stable plan | `BillingPlan` holds `Code`, `Name`, `Description`, `IsPublic`. No seats/features/prices here |
| Version owns product shape | `BillingPlanVersion` holds seat model, seat counts, trial, features, lines |
| Publish immutably | Once a version is **Published**, do not mutate its seats or features. Publish a **new** version instead |
| One current for sale | At most one version per plan with `IsCurrent = true` (what new subscriptions get) |
| Subscription FK | **`TenantSubscription.BillingPlanVersionId`** — required. Entitlements load from this version |
| Price FK | **`TenantSubscription.BillingPlanPriceId`** — required. Must belong to that same plan version |
| No auto-upgrade | Publishing Version 2 does **not** move existing tenants off Version 1. Explicit subscription change only |

```text
TenantSubscription
  └── BillingPlanVersionId   → seats + features (entitlements)
  └── BillingPlanPriceId     → agreed money (price row on that version)
```

## 5. Region pricing

Currency comes from the region. Do not store a conflicting currency on the price row.

```text
Country → Region → Currency
                 → available Gateways
PlanVersion + Region + Interval → BillingPlanPrice (Amount, ExtraSeatAmount)
                                → which Gateways can collect that price
```

Intervals: `Monthly`, `Quarterly`, `Yearly`.

## 6. Published price immutability (important)

A **published** `BillingPlanPrice` (`IsActive = true`, or any row that has already been referenced) must never have its historical commercial values modified in place.

| Rule | Detail |
|------|--------|
| No in-place edit | Do not change `Amount`, `ExtraSeatAmount`, `Interval`, `BillingRegionId`, or other commercial settings on a published row |
| Change = new row | Deactivate the existing record (`IsActive = false`) and **insert** a new `BillingPlanPrice` with the updated amounts and settings |
| Existing subscriptions | Keep their original `BillingPlanPriceId`. Period renewals and invoices for that subscription keep using that row |
| New subscriptions | Resolve the **latest active** price for the **current plan version** + tenant region + chosen interval |
| History kept | Inactive prices remain readable for subscriptions and invoices that still reference them |
| No hard delete | Never hard-delete a price referenced by a subscription or invoice. Soft-deactivate only |
| No automatic reprice | An existing tenant's price must **never** change because the catalog was updated. It changes only through an **explicit** subscription price-change or renewal process (operator or agreed self-serve flow) |

### Scenario — ABC price change only (same plan version)

ABC stays on **Professional PlanVersion 1**. Only the **price row** changes in the catalog.

| When | What happens |
|------|----------------|
| **1 Jan** | ABC subscribes. `BillingPlanVersionId` = PlanVersion 1. `BillingPlanPriceId` = **Price row A** (`Amount = 5000`, active). |
| **Jan–Feb invoices** | From Price row A → **PKR 5,000**. |
| **1 Mar** | Admin changes public monthly price to **PKR 6,000**. Price row A → inactive. **Price row B** created (`Amount = 6000`, active) on the **same** PlanVersion (or on current PlanVersion — still a new price row). |
| **After 1 Mar — ABC** | Still PlanVersion 1 + Price row A → **PKR 5,000**. Invoices unchanged. |
| **New customer** | Current PlanVersion + Price row B → **PKR 6,000**. |
| **ABC → 6000** | Only via explicit subscription price-change / renewal. |

### Scenario — plan version change (seats / features)

| When | What happens |
|------|----------------|
| **1 Jan** | ABC on PlanVersion 1 (e.g. 7 seats, leaves on). |
| **1 Apr** | Admin publishes PlanVersion 2 (e.g. 10 seats, leaves + evaluations). PlanVersion 2 `IsCurrent = true`. |
| **ABC** | Still `BillingPlanVersionId` = PlanVersion 1 until explicit subscription change. |
| **New customer** | Gets PlanVersion 2 + its latest active price. |

Gateways on a price: treat the gateway set as part of the commercial offer. To change gateways on a published price, deactivate and create a new price row with the new `BillingPlanPriceGateway` links (same rule as amounts).

Draft/unpublished prices (never activated, never referenced) may be edited or deleted in the wizard before first publish — optional v1 convenience. Once published or referenced, immutability applies.

## 7. Subscription history (important)

A tenant may have **many** `TenantSubscription` rows over time. Only **one** is current.

| Rule | Detail |
|------|--------|
| One current | At most one row per tenant with `IsCurrent = true` |
| Never overwrite | Plan changes insert a new row. Close the previous row; do not edit its plan or period into a different product |
| History kept | Past rows stay for billing history, audit, and reporting (e.g. Jan Basic → Feb Professional → Mar Enterprise) |
| Entitlements | Always resolve from the current row (`IsCurrent = true`) |
| Invoices | Each invoice points at the subscription row that owned that period |

### Lifecycle

```text
Pending (upgrade target, never current)
Trialing ──► Active ──► PastDue ──► Canceled / Superseded
                │
                └── paid upgrade: close this row (Superseded),
                    activate Pending target → Active + IsCurrent
```

| Status | Meaning |
|--------|---------|
| `Trialing` | In trial; may be current |
| `Active` | Paid / valid period; may be current |
| `PastDue` | Payment failed; may still be current until grace ends |
| `Canceled` | Ended without replacement (churn) |
| `Superseded` | Replaced by a newer subscription (upgrade / downgrade / re-assign) |
| `Pending` | Unpaid upgrade target; **never** `IsCurrent`; grants **no** access |

Only `Trialing`, `Active`, and `PastDue` may have `IsCurrent = true`. When a paid upgrade completes:

1. Set the previous current row: `IsCurrent = false`, `Status = Superseded` (or `Canceled` if leaving), `EndedAt = now` (or period end).
2. Insert the new row: `IsCurrent = true`, `StartedAt = now`, plan / price / seats / period.
3. Do not mutate the old row's `BillingPlanVersionId`, `BillingPlanPriceId`, or historical period bounds used for reporting.

`StartedAt` / `EndedAt` are the commercial lifetime of that subscription record. `CurrentPeriodStart` / `CurrentPeriodEnd` remain the active billing period while the row is current.

## 8. Two scopes

| Scope | Implements `ITenant` | Query filter |
|-------|----------------------|--------------|
| Catalog: region, country, gateway, feature, plan, plan version, plan feature, plan price, plan line | No | None |
| Tenant: subscription, seat adjustment, subscription change, override, usage, invoice, payment | Yes | Existing `TenantId` filter |

`Tenant` gains a commercial country (or the subscription stores `BillingCountryId`). Resolve region from that country.

Platform screens that list every tenant call `IgnoreQueryFilters()`.

## 9. Classes

Namespace: `Suite360.Core.Domain.Entities.Billing`  
Folder: `src/Core/Domain/Entities/Billing/`

### Geography and payments (catalog)

| Class | Role |
|-------|------|
| `BillingRegion` | Pricing zone. Owns `Currency`. |
| `BillingCountry` | ISO country attached to one region. |
| `BillingGateway` | Payment provider definition (`stripe`, `jazzcash`, …). |
| `BillingRegionGateway` | Which gateways are available in a region. |

### Product catalog

| Class | Role |
|-------|------|
| `BillingFeature` | Sellable capability. Code, kind, unit label. **No price.** |
| `BillingPlan` | Stable product identity: code, name, description, public flag. |
| `BillingPlanVersion` | Published snapshot: seats, trial, features, lines. Subscription points here. |
| `BillingPlanFeature` | Feature on a **version**: enabled + quantity. |
| `BillingPlanPrice` | Money for one **version** + region + interval. Immutable once published. |
| `BillingPlanPriceGateway` | Gateways allowed for that price (must be enabled on the region). |
| `BillingPlanLine` | Presentable bullet on a **version**. Display only. |

### Per tenant

| Class | Role |
|-------|------|
| `TenantSubscription` | `BillingPlanVersionId` + `BillingPlanPriceId`. Many rows per tenant; one `IsCurrent`. |
| `TenantFeatureAdjustment` | Extra units for an adjustable quota feature (`users`, `boards`, `projects`, …); copy on upgrade (step 11). |
| `TenantSubscriptionChange` | Pending/completed mid-cycle upgrade (or scheduled downgrade); credit math (step 12). |
| `TenantFeatureOverride` | Extra quantity for one non-seat feature for one tenant. |
| `UsageCounter` | Used amount for metered features (storage). |
| `BillingInvoice` / `BillingInvoiceLine` | Commercial snapshot columns + line types; never reprint from live catalog. |
| `BillingPayment` | Payment against an invoice. |
| `BillingWebhookEvent` | Gateway event id for idempotency (not `ITenant`). |

### Enums (`BillingEnums.cs`)

| Enum | Values |
|------|--------|
| `BillingFeatureKind` | `Boolean`, `Quota`, `Metered` |
| `SeatBillingModel` | `PerSeat`, `SeatBundle` |
| `BillingInterval` | `Monthly`, `Quarterly`, `Yearly` |
| `BillingPlanVersionStatus` | `Draft`, `Published`, `Retired` |
| `SubscriptionStatus` | `Trialing`, `Active`, `PastDue`, `Canceled`, `Superseded`, `Pending` |
| `FeatureAdjustmentStatus` | `PendingPayment`, `Active`, `Canceled` |
| `InvoiceStatus` | `Draft`, `Open`, `Paid`, `Void`, `Uncollectible` |
| `PaymentStatus` | `Pending`, `Succeeded`, `Failed`, `Refunded` |
| `InvoiceKind` | `Renewal`, `MidCycleSeatPurchase`, `PlanUpgrade`, `OneOff` |
| `InvoiceLineType` | `BasePlan`, `ExtraSeats`, `UpgradeNewProrated`, `UpgradeCredit`, `CarryoverCredit`, `Tax`, `Other` |
| `SubscriptionChangeType` | `Upgrade`, `DowngradeScheduled` |
| `SubscriptionChangeStatus` | `PendingPayment`, `Completed`, `Failed`, `Canceled` |

### Application classes (later steps)

| Class | Role |
|-------|------|
| `BillingPricing` | Seat total for a price row + seat count |
| `IEntitlementService` | Enabled, limit, used for the current tenant |
| `RequiresFeatureAttribute` / entitlement middleware | API gate |
| Platform plan wizard services | Basics → seats → features → prices → listing |

Do not reuse `Permission` as a billable feature. Do not use `BillingFeature.DefaultUnitPrice` or `BillingFeaturePrice`. Those ideas were dropped.

## 10. Seed catalog

### Regions / countries / gateways (examples)

| Region | Currency | Countries | Gateways |
|--------|----------|-----------|----------|
| `us` | USD | US, CA | Stripe |
| `me` | AED | AE, SA, QA | Stripe |
| `sa` | PKR | PK | JazzCash, EasyPaisa, Stripe |

### Features (no prices)

| Code | Kind | Enforced on |
|------|------|-------------|
| `users` | Quota | Creating a user (seats). Required on every plan via seat fields. |
| `employees` | Quota | Creating an employee (if billed separately; otherwise fold into seats) |
| `projects` | Quota | Creating a project |
| `boards` | Quota or Boolean | Boards module / max boards |
| `leaves` | Boolean | Leave controllers |
| `attendance` | Boolean | Attendance controllers |
| `reimbursements` | Boolean | Reimbursement controllers |
| `assets` | Boolean | Asset controllers |
| `jobs` | Boolean | Job controllers |
| `calendar` | Boolean | Calendar controllers |
| `evaluations` | Boolean | Evaluation controllers |
| `resourcing` | Boolean | Resourcing controllers |
| `integrations` | Boolean | ZKTeco, Timelinks, Google Calendar |
| `storage` | Metered | `FileService` before save |

Seat caps come from `BillingPlanVersion` (`IncludedSeats` / `AdditionalSeats`), not from a `users` quantity row, unless you mirror them for one entitlement reader.

### Default tenant

Assign the default tenant a country (e.g. `PK` → `sa`), an internal `unrestricted` plan with **PlanVersion 1** (`IsCurrent = true`, all features on, high seat cap, `IsPublic = false`), and a zero-amount active price on that version. Subscription stores that `BillingPlanVersionId` + `BillingPlanPriceId`. Turn enforcement on only after that subscription exists.

## 11. Access rules

Access follows the **current** subscription only (`IsCurrent = true`).

| Current subscription status | Reads of paid modules | Creates |
|-----------------------------|----------------------|---------|
| `Trialing`, `Active` | Allowed when the feature is on | Allowed while under seat / feature limits |
| `PastDue` | Allowed when the feature is on | Blocked |
| No current row, or current is `Canceled` / period ended | Billing and login only | Blocked |

`Superseded` rows are never current. They are history only.

**Quota create path (users / boards / projects):**

```text
Entitlements (version features on)
  → purchasedLimit(feature) = base + Active TenantFeatureAdjustment
  → liveCount(feature)   // 1 per user, board, or project
  → Allow create only if liveCount + 1 ≤ purchasedLimit
```

`PendingPayment` adjustments do **not** increase limits until the mid-cycle invoice is **Paid**.

A mid-cycle **upgrade** activates the new subscription only after the upgrade invoice is paid (step 12). Mid-cycle **downgrades** are scheduled for the next renewal by default. Existing data stays; new creates that would pass a lower limit are blocked once the lower plan is current.

## 12. Plan wizard → tables

| Step | Writes |
|------|--------|
| Basics | `BillingPlan` name, code, description; create/edit a `BillingPlanVersion` (draft) |
| Seats & billing | Version seat fields + `TrialDays` |
| Features | `BillingPlanFeature` on the **version** |
| Prices | `BillingPlanPrice` on the **version** + gateways; price change = deactivate + insert |
| Listing | `BillingPlanLine` on the **version** |
| Publish | Version `Status = Published`, set `IsCurrent` (clear previous current) |

## 13. Build order

| Step | File | Build |
|------|------|-------|
| 00 | [tasks/00-regions-countries-gateways.md](./tasks/00-regions-countries-gateways.md) | Region, country, gateway entities |
| 01 | [tasks/01-domain-classes.md](./tasks/01-domain-classes.md) | Feature, plan, plan version, price, line, tenant classes |
| 02 | [tasks/02-ef-migration.md](./tasks/02-ef-migration.md) | DbSets, filters, migration |
| 03 | [tasks/03-seed.md](./tasks/03-seed.md) | Geography, features, unrestricted plan, default tenant |
| 04 | [tasks/04-pricing.md](./tasks/04-pricing.md) | Seat and regional price calculation |
| 05 | [tasks/05-entitlements.md](./tasks/05-entitlements.md) | Tenant entitlements |
| 06 | [tasks/06-enforcement.md](./tasks/06-enforcement.md) | API feature and seat/limit checks |
| 07 | [tasks/07-usage.md](./tasks/07-usage.md) | Counters and daily reconciliation |
| 08 | [tasks/08-tenant-api.md](./tasks/08-tenant-api.md) | Subscription, usage, invoices APIs |
| 09 | [tasks/09-platform-admin.md](./tasks/09-platform-admin.md) | Plan wizard and plan assignment |
| 10 | [tasks/10-payments.md](./tasks/10-payments.md) | Invoices, payments, payment gateways, webhooks |
| 11 | [tasks/11-seat-adjustments.md](./tasks/11-seat-adjustments.md) | Feature adjustments (`users`/boards/projects) + proration |
| 12 | [tasks/12-subscription-changes.md](./tasks/12-subscription-changes.md) | Mid-cycle upgrades, plan changes, prorated credit |
| 13 | [tasks/13-frontend.md](./tasks/13-frontend.md) | Plan wizard UI and tenant billing page |
| 14 | [tasks/14-external-product-linking.md](./tasks/14-external-product-linking.md) | Paused. Link a price to a Stripe or Polar product. Do this last. |
| 15 | [tasks/15-organization-creation.md](./tasks/15-organization-creation.md) | Company, profile, owner user. Owner role follows the first subscription. |

Steps 00–06 are the smallest complete version (assign plans by hand, enforce limits). Step **10** unlocks payments through instant checkout. Steps **11–12** add mid-cycle seats and plan upgrades (activate only after Paid). Step **13** is UI. Step **15** creates the company and its owner. Step **14** is paused and stays last.

**Step 12 depends on 04, 08, and 10.** It also integrates with **11** when a tenant upgrades and changes seat quantity together. Pricing, seat adjustments, payments, and subscription upgrades each keep a single responsibility.

### Mid-cycle plan upgrades (step 12 summary)

```text
UnusedCredit = CurrentPlanPrice × RemainingDays / TotalPeriodDays
NewPlanProratedAmount = NewPlanPrice × RemainingDays / TotalPeriodDays
AmountPayable = NewPlanProratedAmount − UnusedCredit
```

Upgrade invoice: positive prorated new plan line + negative unused-credit line. New subscription becomes current **only after** payment succeeds. Keep original `CurrentPeriodEnd`. Next renewal = full new plan price. Downgrades default to next renewal.

## 14. Out of scope / deferred

Until step 10:

- Card capture, tax, and dunning retries (gateway-owned)

Until step 12:

- Mid-cycle plan upgrades and prorated credit (implemented in step 12)
- Mid-cycle downgrades are scheduled for the next renewal by default

Always out of scope / rejected:

- Deleting tenant data when a trial ends
- Overwriting or deleting past `TenantSubscription` rows
- Mutating published `BillingPlanVersion` seats/features in place
- Mutating or hard-deleting published / referenced `BillingPlanPrice` rows
- Feature-level unit prices that sum into the plan total
- Activating an upgrade or mid-cycle seats before successful payment
