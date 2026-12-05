# 08 — Tenant billing API

**Status:** Not started  
**Depends on:** 05, 07  
**Blocks:** 11, 12, 13

## Goal

The signed-in tenant can see its plan, seats, usage, prices (for its region), and invoices. Changing the plan stays platform-only until self-serve checkout exists.

## Permission

Add `read_billing` under a Billing permission group in `Permissions`. Seed it for the admin role.

## Endpoints

`BillingController` under `src/WebApi/Controllers/`.

| Method | Path | Returns |
|--------|------|---------|
| GET | `/api/billing/entitlements` | Enabled / limit / used for current tenant |
| GET | `/api/billing/subscription` | **Current** subscription (`IsCurrent`) |
| GET | `/api/billing/subscriptions` | History: all rows for this tenant, newest first |
| GET | `/api/billing/seats` | Capacity, used, active adjustments |
| POST | `/api/billing/seats/adjustments` | Mid-cycle extra seats (step 11; after payments) |
| POST | `/api/billing/subscription/upgrade` | Quote + start upgrade (step 12; PendingPayment until Paid) |
| POST | `/api/billing/subscription/downgrade` | Schedule downgrade for next renewal (step 12) |
| GET | `/api/billing/invoices` | Invoices for this tenant |

Tenant id always comes from the token, never from the query string.

`/api/billing/entitlements` may be allowed for any authenticated user (for nav hiding) with a slim DTO: `FeatureCode`, `IsEnabled`, `Limit`, `Used`. Keep money on the subscription endpoint.

## Current subscription response

- `Id`, `IsCurrent`, `Status`, `StartedAt`, `EndedAt`
- Plan code/name + **`BillingPlanVersionId`**, `VersionNumber`
- Seat model and counts from **that version**
- `BilledSeats`, max seats
- `CurrentPeriodEnd`, trial
- Assigned price (`BillingPlanPriceId`, may be inactive): region, currency, interval, `Amount`, `ExtraSeatAmount`, `IsActive`
- Seat capacity: `IncludedSeats`, active adjustment qty, **purchased capacity**, active user count
- Active / pending `TenantSeatAdjustment` summary
- Features and lines from **that version**
- Overrides

## History response

List items: `Id`, plan code/name, **version number**, `Status`, `IsCurrent`, `StartedAt`, `EndedAt`, period bounds, billed seats. Enough for "Jan Basic v1 → Feb Professional v1 → Mar Enterprise v2".

## Acceptance criteria

- [ ] Tenant with `read_billing` sees only its own current subscription, history, and invoices
- [ ] `/subscription` returns the `IsCurrent` row only
- [ ] `/subscriptions` returns past superseded rows and does not hide them
- [ ] Amounts come from the subscription's assigned `BillingPlanPriceId` (even if that price is now inactive), not from the latest catalog price or feature sums (ABC still sees 5000 after public price becomes 6000)
- [ ] Entitlements match `EntitlementService`
- [ ] Another tenant cannot pass an id to read this data

## Notes

Invoice list is empty until step 10 writes rows. Plan and usage still show.
