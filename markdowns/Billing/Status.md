# Billing — Status

Last updated: 2026-11-30

| ID | Task | Status | Notes |
|----|------|--------|-------|
| 00 | Regions, countries, gateways | Done | Region, country, gateway, and region-gateway tables, APIs, and admin screens |
| 01 | Domain classes and enums | Partial | Catalog classes exist. No subscription, adjustment, invoice, or payment class |
| 02 | EF DbSets, filters, migration | Partial | 12 catalog DbSets are mapped. Tenant sets and filters are not |
| 03 | Seed catalog and default plan | Not started | Unrestricted version + subscription |
| 04 | Seat and region pricing | Not started | Bundle/per-seat, Prorate, upgrade credit |
| 05 | Entitlement service | Not started | Capacity = included + Active adjustments |
| 06 | API enforcement | Not started | Entitlements → capacity → users → API |
| 07 | Usage counters and reconcile | Not started | Hangfire daily job |
| 08 | Tenant billing API | Not started | Subscription, usage, invoices |
| 09 | Platform admin / plan wizard | Partial | Admin create and edit save plan, version, features, lines, prices, and gateways. Tenant assign is not built |
| 10 | Invoices, payments, webhooks | Not started | Instant checkout. Renewal, seats, plan upgrade Paid |
| 11 | Feature adjustments | Not started | users/boards/projects extras; activate on Paid |
| 12 | Subscription changes | Not started | Mid-cycle upgrade + unused credit |
| 13 | Frontend | Not started | Tenant billing page. Admin catalog screens already exist |
| 14 | External product linking | Paused | Last step. Instant checkout does not need it. |
| 15 | Organization creation | Partial | `POST /api/admin/organizations` creates Tenant, TenantDetail, Settings, and the owner. Subscription still follows later |

## Plan create and checkout

Plan create saves the plan, its first version, features, lines, prices, and gateway rows. It does not create a Stripe or Polar product. Gateway rows stay `Pending` with no product id.

Billing uses instant checkout. The amount is calculated when the user pays, and that amount is what the checkout charges. External product linking is task 14 and stays last.

## Overall

Catalog tables and the admin plan screens are in place. Tenant subscription, invoices, entitlements, and checkout are not. Build order from here: seed (03) and pricing (04) → entitlements (05) → enforcement (06) → organization creation (15) → instant checkout (10) → seat adjustments (11) → upgrades (12) → tenant frontend (13) → external product linking (14, paused).
