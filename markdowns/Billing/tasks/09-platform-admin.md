# 09 — Platform admin / plan wizard

**Status:** Partial  
**Depends on:** 04, 05  
**Blocks:** 10, 11

Admin create and edit save the plan, first version, features, lines, prices, and gateways. Assigning a subscription to a tenant is not built.

## Goal

An operator maintains geography, builds a plan through the wizard (basics → seats → features → prices → listing), assigns it to a tenant, and adds feature overrides.

There is no host role today. Add a `platform_admin` claim or config allow-list on `/api/platform/*`. Use `IgnoreQueryFilters()` when reading other tenants' subscriptions.

## Endpoints (sketch)

| Area | Paths |
|------|--------|
| Regions / countries / gateways | `/api/platform/regions`, `/countries`, `/gateways`, region-gateway links |
| Features | `/api/platform/features` |
| Plans | `/api/platform/plans` |
| Plan versions | `/api/platform/plans/{id}/versions` (draft, publish, list) |
| Version features | `/api/platform/plan-versions/{id}/features` |
| Version prices | `/api/platform/plan-versions/{id}/prices` (+ gateways) |
| Version lines | `/api/platform/plan-versions/{id}/lines` |
| Assign | `/api/platform/tenants/{tenantId}/subscription` |
| Overrides | `/api/platform/tenants/{tenantId}/overrides` |

## Wizard behavior

### 1 — Basics

Plan name, code, description. Create or open a **draft `BillingPlanVersion`**.

### 2 — Seats & billing

On the **version**:

- Choose **Per seat** or **Seat bundle**.
- Bundle: `IncludedSeats`, `MinimumSeats`, `AdditionalSeats`, `TrialDays`.
- Banner copy example: "Covers 7 seats for the base price. Up to 5 extra seats (12 total), each billed at the region's extra seat price."

### 3 — Features

On the **version**: toggle modules and quantities. No unit prices here.

### 4 — Prices

For each **new** row:

- Region (currency shown from region)
- Interval (`Monthly` / `Quarterly` / `Yearly`)
- `Amount` (per seat or whole bundle)
- `ExtraSeatAmount` optional
- Active / Featured
- Gateways: at least one, from that region's enabled gateways

**Changing a published price (required behavior):**

1. UI/API must not PATCH `Amount` / `ExtraSeatAmount` / region / interval / gateways on the existing id.
2. Deactivate the existing record (`IsActive = false`, `DeactivatedAt`).
3. Create a new `BillingPlanPrice` with the updated commercial settings and gateways (`ReplacedPriceId` = old id).
4. Leave every existing `TenantSubscription.BillingPlanPriceId` pointing at the old row. **Catalog update ≠ tenant reprice.**
5. New assigns / checkouts use the latest active price for plan + region + interval.
6. List endpoint returns active prices by default; include inactive when `includeInactive=true` (needed for admin audit and for subscriptions still on old prices).
7. Delete endpoint: refuse if any subscription or invoice references the price. Prefer deactivate only.

**Explicit tenant price-change** (separate from catalog update; supports the ABC scenario):

| Endpoint (sketch) | Behavior |
|-------------------|----------|
| `POST /api/platform/tenants/{tenantId}/subscription/price-change` | Body: target `BillingPlanPriceId` (e.g. v2). Supersede current subscription (or dedicated history-preserving flow) so the **new** current row references that price. Past invoices unchanged. |
| Catalog `UpdatePrice` | Must **not** call this. Must not loop tenants. |

UI copy: changing the public price does not affect existing customers until you run a subscription price-change or they go through an agreed renewal that opts into the new price.

### 5 — Listing

`BillingPlanLine` bullets for the public card.

### Assign / change plan

**Do not update** the current row's `BillingPlanVersionId` or `BillingPlanPriceId` in place.

In one transaction:

1. If a current subscription exists: set `IsCurrent = false`, `Status = Superseded`, `EndedAt = utcNow` (or period end if deferred).
2. Insert a new `TenantSubscription` with `IsCurrent = true`, `StartedAt`, `ReplacedSubscriptionId = previous.Id`, **`BillingPlanVersionId`** (current version of the chosen plan, or an explicit version id), **`BillingPlanPriceId`** = latest active price on **that version** for the tenant's region + interval, `BilledSeats`, status, period.
3. Set tenant country if missing.
4. Do not delete tenant data or old subscription rows. Next create hits the new limits from the new current row.

Optional: schedule the switch at `CurrentPeriodEnd` (create the new row with `IsCurrent = false` until a job promotes it). v1 can switch immediately.

## Acceptance criteria

- [ ] Non-platform user gets `403`
- [ ] Bundle example saves seat fields and a region price with extra seat amount
- [ ] `BillingPricing.SeatTotal` for 9 seats matches the UI math
- [ ] Assigning a new plan leaves the previous subscription row intact with `Superseded`
- [ ] After assign, exactly one `IsCurrent` row; entitlements follow the new plan
- [ ] New assign stores `BillingPlanVersionId` (current version) + latest active `BillingPlanPriceId` on that version
- [ ] Publishing PlanVersion 2 does not change existing tenants' `BillingPlanVersionId`
- [ ] API rejects mutating seats/features on a Published version (must create a new version)
- [ ] Changing a published price leaves old subscriptions on the old `BillingPlanPriceId` (ABC stays on 5000)
- [ ] Catalog price / version publish does not invoke tenant reprice for any tenant
- [ ] Explicit `subscription/price-change` (or version change) moves only the targeted tenant
- [ ] API rejects in-place update of commercial fields on a published price
- [ ] API rejects hard-delete when the price or version is referenced
- [ ] Price gateway rejected if not enabled on the region
- [ ] Unrestricted plan can stay `IsPublic = false`

## Notes

Self-serve checkout is not this step.
