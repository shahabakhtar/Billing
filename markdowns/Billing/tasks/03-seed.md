# 03 — Seed catalog and the default plan

**Status:** Not started  
**Depends on:** 02  
**Blocks:** 05, 06

## Goal

Insert geography, gateways, features, an internal unrestricted plan, and a subscription for the default tenant. Enforcement must not ship before this seed exists.

## Geography and gateways

Same table as [00-regions-countries-gateways.md](./00-regions-countries-gateways.md). Idempotent upsert by `Code`.

## Features

Insert the feature list from [Plan.md](../Plan.md) section 10. No prices on features.

## Unrestricted plan + version 1

| Field | Value |
|-------|-------|
| Plan `Code` | `unrestricted` |
| Plan `IsPublic` | `false` |
| Version `VersionNumber` | 1 |
| Version `Status` | `Published` |
| Version `IsCurrent` | `true` |
| `SeatBillingModel` | `SeatBundle` (or `PerSeat`; fine if amount is 0) |
| `IncludedSeats` | High number (e.g. 100000) |
| `MinimumSeats` | 1 |
| `AdditionalSeats` | `null` (unlimited) |
| `TrialDays` | 0 |
| Every `BillingPlanFeature` | On this version; enabled; high `Quantity` for quotas |
| `BillingPlanPrice` | On this version; active; default tenant region; `Amount = 0` |
| Plan lines | Optional on this version |

## Default tenant

| Field | Value |
|-------|-------|
| `TenantId` | `Tenant.DefaultTenantId` |
| `BillingCountryId` | e.g. `PK` |
| `BillingPlanVersionId` | unrestricted version 1 |
| `BillingPlanPriceId` | the zero price on that version |
| `IsCurrent` | `true` |
| `Status` | `Active` |
| `StartedAt` | seed time |
| `EndedAt` | `null` |
| `BilledSeats` | Current user count or `IncludedSeats` |

Seed is idempotent. Running twice does not duplicate codes or a second current subscription. If a current row already exists for the default tenant, leave it.

## Acceptance criteria

- [ ] Regions, countries, and gateways exist after seed
- [ ] All feature codes exist
- [ ] `unrestricted` plan has Published version 1 with seats + every feature
- [ ] Default tenant subscription has `BillingPlanVersionId` + `BillingPlanPriceId`
- [ ] Default tenant has exactly one `IsCurrent` subscription (`Active`) and a country
- [ ] Seed can run more than once without creating a second current row

## Locked

`unrestricted` cannot be edited or deleted. That includes the plan, its versions, features, lines, prices, price gateways, and extra unit prices. The admin screens hide those actions. The APIs reject them with "This plan cannot be changed."

The seed is the only writer. The admin screens and the plan APIs still cannot change it. On each API start the seed writes the current feature catalog and the plan values from code onto the existing plan: name, description, active, private, version, every active feature enabled, and the zero price. A feature removed from the catalog is turned off on this plan. A new feature is added. It creates the plan only when active features, an active region, and an enabled gateway on that region already exist. The default tenant subscription is attached later, when `TenantSubscription` exists. That subscription cannot be cancelled, replaced, or renewed.

## Notes

Public plans (`starter`, `team`) are created in step 09 through the plan wizard, not in this seed.
