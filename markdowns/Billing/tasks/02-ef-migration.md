# 02 — EF DbSets, filters, and migration

**Status:** Partial  
**Depends on:** 00, 01  
**Blocks:** 03

`AppDbContext` maps the 12 catalog sets: regions, countries, gateways, region gateways, features, plans, versions, plan features, lines, prices, price gateways, and price feature extras. Tenant sets and tenant filters are not mapped.

## Goal

Persist all billing classes in `AppDbContext` and add one migration.

## DbSets

- `BillingRegions`, `BillingCountries`, `BillingGateways`, `BillingRegionGateways`
- `BillingFeatures`, `BillingPlans`, `BillingPlanVersions`, `BillingPlanFeatures`
- `BillingPlanPrices`, `BillingPlanPriceGateways`, `BillingPlanLines`
- `TenantSubscriptions`, `TenantFeatureAdjustments`, `TenantSubscriptionChanges`, `TenantFeatureOverrides`, `UsageCounters`
- `BillingPlanPriceFeatureExtras` (optional extras for non-user quotas)
- `BillingInvoices`, `BillingInvoiceLines`, `BillingPayments`
- `BillingWebhookEvents` (no tenant filter)

## Query filters

Apply the existing tenant filter only to `ITenant` sets:

```csharp
b.HasQueryFilter(x => Tenant.IsSet && x.TenantId == Tenant.Id);
```

All catalog sets (region through plan line) have **no** tenant filter.

## Indexes and constraints

| Entity | Rule |
|--------|------|
| `BillingRegion` | Unique `Code` |
| `BillingCountry` | Unique `Code` |
| `BillingGateway` | Unique `Code` |
| `BillingRegionGateway` | Unique `(BillingRegionId, BillingGatewayId)` |
| `BillingFeature` | Unique `Code` |
| `BillingPlan` | Unique `Code` |
| `BillingPlanVersion` | Unique `(BillingPlanId, VersionNumber)`; **filtered unique** on `BillingPlanId` where `IsCurrent = true` |
| `BillingPlanFeature` | Unique `(BillingPlanVersionId, BillingFeatureId)` |
| `BillingPlanPrice` | Index `(BillingPlanVersionId, BillingRegionId, Interval)`; **filtered unique** where `IsActive = true`; store `Currency` snapshot; FK `ReplacedPriceId` |
| `BillingPlanPriceGateway` | Unique `(BillingPlanPriceId, BillingGatewayId)` |
| `BillingPlanLine` | Index `BillingPlanVersionId` |
| `TenantSubscription` | Required FKs `BillingPlanVersionId`, `BillingPlanPriceId`; filtered unique `IsCurrent` per tenant; index `(TenantId, StartedAt)`; concurrency `RowVersion` |
| `TenantSubscription` | Optional FK `ReplacedSubscriptionId` → `TenantSubscription` |
| `TenantFeatureAdjustment` | Required `BillingFeatureId` + `BillingPlanPriceId`; `Quantity > 0`; index `(TenantSubscriptionId, BillingFeatureId, Status)`; concurrency `RowVersion` |
| `BillingPlanPriceFeatureExtra` | Unique `(BillingPlanPriceId, BillingFeatureId)` |
| `TenantSubscriptionChange` | Index `(TenantId, Status)`; FK to from/to subscription and invoice; concurrency `RowVersion` |
| `TenantFeatureOverride` | Unique `(TenantId, BillingFeatureId)` |
| `UsageCounter` | Unique `(TenantId, FeatureCode, PeriodStart)` |
| `BillingInvoice` | Unique `Number`; snapshot columns required; concurrency `RowVersion` |
| `BillingWebhookEvent` | Unique `(GatewayCode, ExternalEventId)`; **no** tenant filter |

Money columns: `decimal(18, 2)`. Enums as integers. Use EF concurrency tokens (`IsRowVersion`) on version, subscription, seat adjustment, subscription change, and invoice.

Optional: store `BillingCountryId` on `Tenant` as well if signup sets country before a subscription exists. Prefer one clear owner; document it in the migration notes.

## Acceptance criteria

- [ ] DbSets registered
- [ ] Tenant filter on tenant-owned sets only
- [ ] Migration applies on an empty database
- [ ] Catalog readable with no tenant set
- [ ] Tenant rows hidden when no tenant is set
- [ ] Second row with `IsCurrent = true` for the same tenant fails at the database
- [ ] Second `IsCurrent` version for the same plan fails at the database
- [ ] Second **active** price for the same plan-version + region + interval fails at the database
- [ ] Inactive historical prices and non-current plan versions remain queryable
- [ ] Subscription FKs to version and price use Restrict (no cascade delete)
- [ ] `BillingWebhookEvents` unique on gateway + external event id
- [ ] Invoice snapshot columns are mapped

## Notes

Platform admin queries use `IgnoreQueryFilters()` when listing every tenant's subscriptions (current + history).

Do **not** cascade-delete `BillingPlanVersion` or `BillingPlanPrice` rows referenced by subscriptions or invoices. Prefer Restrict on subscription/invoice FKs.
