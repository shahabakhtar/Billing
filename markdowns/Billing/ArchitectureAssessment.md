# Billing — Architecture Assessment and Roadmap

Date: 2026-12-05

> **Update:** decisions made after this review, and the current task list, are in [Roadmap.md](./Roadmap.md). Where the two differ (for example interval location, seats, the feature catalog, statuses), Roadmap.md wins.

Scope: `Backend/` (this repo), `FrontEnd/`, and every file under `markdowns/`.
No application code was changed to write this document.

## 1. Summary

The repo is a clean four-project .NET 9 solution that builds (0 errors, 34 nullable warnings). The EF model is in sync with its one migration (`20261204135516_Init`). Every billing entity is already mapped, but the only behaviour is login, logout and `/api/me`. There are no billing services, no billing controllers, no tests, no frontend and no git history.

The documentation does not describe this repo. It was written for billing **inside Suite360** (namespace `Suite360.*`, paths `src/` and `web/`, `Tenant` and `TenantDetail`, Hangfire, `FileService`, leave and board controllers). This repo is a **standalone billing service for several products** (`Applications`: Suites, TimeLinks, Mattermost; `Organization` holds each product's org id; portals are `System`, `ServicePortal`, `ServiceClient`). The "Done" and "Partial" rows in `Status.md` and the daily logs describe Suite360 work. Almost none of that work exists here.

Two things must be settled before any feature work:

1. **The service boundary.** Enforcement, usage counting and owner permissions were designed to run inside the product. In a separate service they become cross-service contracts.
2. **The documents contradict each other** on about a dozen business rules (section 4). The code follows `tasks/01-domain-classes.md`. The newest document, `BillingStructure.md` (2026-12-02/03), describes a different model.

## 2. What exists

### Solution

| Project | Contents | State |
|---|---|---|
| `Billing.Core` | Entities, enums, `IEntity`, `ITenant`, `ISoftDelete`, `ILogCreated`, `ILogUpdated` | All billing entities present, all anemic (property bags) |
| `Billing.Application` | `AuthService`, `IGenericRepository`, specifications, pagination, exceptions, DTOs | Auth only |
| `Billing.Infrastructure` | `AppDbContext`, generic repository, user repository, JWT factory, soft-delete interceptor | Complete mapping, tenant query filter |
| `Billing.WebApi` | `AuthController`, `MeController`, auth and permission middleware, exception middleware, seeders | Auth only |
| Tests | — | None |
| `FrontEnd/` | — | Empty |

Packages are managed centrally (`Directory.Packages.props`): EF Core 9.0.11, Npgsql 9.0.4, FluentValidation 12, AutoMapper 14, Serilog, Scalar.

### Entities by area

| Area | Entities | Notes |
|---|---|---|
| Products | `Application`, `ApplicationFeature` | Seeded: suites, timelinks, mattermost |
| Organization (the tenant) | `Organization`, `OrganizationDetail`, `OrganizationSettings` | `ITenant.TenantId` = `Organization.Id` |
| Geography | `BillingRegion`, `Country`, `BillingCountry`, `BillingRegionGateway`, `Currency` (USD, AED, PKR) | |
| Gateways | `BillingGateway` | Seeded: cash, polar, stripe |
| Catalog | `BillingFeature`, `BillingPlan`, `BillingPlanVersion`, `BillingPlanFeature`, `BillingPlanPrice`, `BillingPlanPriceGateway`, `BillingPlanPriceFeatureExtra` | No `BillingPlanLine` |
| Presentation | `BillingPlanPresentation`, `…Section`, `…Item` | jsonb configuration |
| Subscriptions | `TenantSubscription`, `TenantFeatureAdjustment`, `TenantSubscriptionChange`, `TenantFeatureOverride`, `UsageCounter` | Shape follows task 01 |
| Invoicing | `BillingInvoice`, `BillingInvoiceLine`, `BillingPayment`, `BillingWebhookEvent` | Shape follows task 01, not `BillingStructure.md` |
| Identity | `User`, `Role`, `Permission`, `RolePermission`, `UserLoginToken`, `UserLoginHistory` | Server-side session table checked on each request |

### Conventions to keep

- Entities implement `IEntity`. Tenant-owned rows implement `ITenant`. Catalog rows do not.
- A global query filter is applied by reflection to `ITenant` and `ISoftDelete` types.
- `SaveChanges` stamps `TenantId`, `CreatedAt`, `UpdatedAt` and `UpdatedBy`.
- Services live in `Application/Services`. Queries use `ISpecification<T>` plus `IGenericRepository<T>`.
- Responses are wrapped in `ApiResponseObject`. Errors are typed exceptions mapped by `GlobalExceptionHandlerMiddleware`.
- Authorization uses `[RequiredPermissions]` and `[RequirePortal]`, or namespaces `Controllers.Admin`, `Controllers.Portal` and `Controllers.Client`.
- Static seed sets (`Applications.ApplicationSet()`, `BillingGateways.GatewaySet()`, `Permissions.PermissionSet()`) are upserted on startup.
- Nullable reference types are **enabled** in this repo. Task 15 says "this project does not enable nullable", which is true of Suite360 only.

## 3. Service boundary (blocking decision)

These tasks assume billing runs inside the product process:

| Task | Suite360 assumption | What it means for a standalone service |
|---|---|---|
| 06 Enforcement | `[RequiresFeature]` on Suite360 controllers | The product enforces. Billing exposes an entitlement read API, and possibly a client library or a signed entitlement token. |
| 07 Usage | Count users, boards and projects in the same database | Products report counts to billing (push), or billing asks for them (pull). Billing cannot count rows it does not own. |
| 15 Owner role | `TenantFeaturePermissionService` edits Suite360 roles | Billing publishes "entitlements changed". Each product updates its own roles. |
| 03 Default tenant | Suite360's default tenant gets the unrestricted plan | Decide which organization in this service is the default, and which products it covers. |
| Provisioning | Not covered | Who creates the Suites, TimeLinks or Mattermost org, and when is the id stored on `Organization`? |

Recommendation: billing is the **source of truth for entitlements and money**. Products are the **source of truth for usage and enforcement**. Products call a versioned, service-authenticated API (`GET /api/service/entitlements/{orgId}`) and report usage counts. Billing notifies products through an **outbox** (a table written in the same transaction, then delivered by a background worker), so a lost notification cannot leave a paid upgrade unapplied.

Open points:

- Service-to-service authentication: shared API key per application, or OAuth client credentials.
- If billing is unreachable, does the product fail open (allow) or fail closed (block)? How long may it cache entitlements?

## 4. Contradictions in the documentation

Each row needs one decision. The code column shows what is built today.

| # | Topic | Plan.md / tasks 01, 04 | BillingStructure.md / daily logs | Code |
|---|---|---|---|---|
| 1 | Where features live | §1: "on the plan". §4 and task 01: on the version | On the version (daily log 11-26 says plan) | Version, `BillingPlanFeature → ApplicationFeature` |
| 2 | Feature catalog | `BillingFeature` | `BillingFeature` | **Both.** Plan features use `ApplicationFeature`. Adjustments, overrides and price extras use `BillingFeature`. An adjustment cannot be matched to a plan feature. |
| 3 | Plan lines | On the version (task 01) | On the plan | Missing. Presentation may replace them. |
| 4 | Billing interval | On the price, with several intervals per version | On `BillingPlan`, one price per region | On the price |
| 5 | Seat fields | On the version (`IncludedSeats`, `MinimumSeats`, `AdditionalSeats`). Task 01's header says they are on the `users` feature row | Not on the version | On the version |
| 6 | `SubscriptionStatus` | `Trialing=0 … Pending=5`. Pending = unpaid upgrade target | `Pending=0 … OnTrial=5`. Pending = new, unpaid assignment | Task 01 values |
| 7 | Is a new unpaid subscription current? | No such case | "Not current, grants nothing". With no trial, a new org has no access until paid | — |
| 8 | `InvoiceStatus` | Draft, Open, Paid, Void, Uncollectible | Open, Paid, PartiallyPaid, Overdue, Expired, Voided, Cancelled | Task 01 values |
| 9 | `InvoiceLineType` | BasePlan, ExtraQuota, UpgradeNewProrated, UpgradeCredit, … | Plan, ExtraUsers, ExtraProjects, ExtraBoards | Task 01 values |
| 10 | Payment entity | `BillingPayment` | `BillingInvoicePayment` with receipt, notes, attachment, `RecordedByUserId`, `IdempotencyKey` | `BillingPayment`, no cash audit fields |
| 11 | Subscription snapshot | Price referenced by id | Amount, currency, interval, plan code and name copied onto the subscription | By id only |
| 12 | Period length | Proration by days in the period | Monthly = 30 days, yearly = 365 days, quarterly undefined | — |
| 13 | Gateways | stripe, jazzcash, easypaisa | cash, polar, stripe | cash, polar, stripe |
| 14 | Downgrade below current usage | Existing data kept, new creates blocked | — | — |
| 15 | Upgrade with negative payable | Clamped to 0, credit forfeited (task 04) | — | — |

My recommended resolutions (each still needs your approval, because they are business rules):

- **1, 3, 5:** Features, seats and lines (or presentation) belong to the **version**. That is what makes "published versions are immutable" enforceable.
- **2:** One feature catalog, `ApplicationFeature`, because plans bundle features from several products. Remove `BillingFeature` and point adjustments, overrides and price extras at `ApplicationFeature`.
- **4:** Interval on the **price**. It allows monthly and yearly pricing on one version without duplicating the plan.
- **6–10:** Merge the two lifecycles into one. Keep task 01's subscription states and add the cash invoice states from `BillingStructure.md` (`Overdue`, `Expired`). Add the cash audit fields to the payment. Renumber the enums now, while no production data exists.
- **11:** Keep both. The price id gives traceability. Snapshot columns make history independent of the catalog. Invoices already snapshot.
- **12:** Calendar periods anchored to the start date (for example 15 Jan → 15 Feb), with proration by actual days. Fixed 30 and 365 days drift from the calendar. This is a product decision.

## 5. Technical findings in the code

Ordered by impact.

| # | Finding | Effect | Fix |
|---|---|---|---|
| T1 | `RowVersion` is `byte[]` marked `IsConcurrencyToken()`. PostgreSQL does not generate it and no code updates it. | Optimistic concurrency **never fires**. Two webhooks or two admins can both "win" a subscription flip or a publish. | Use PostgreSQL `xmin` (`uint Version` with `IsRowVersion()` in Npgsql). Back critical transitions with filtered unique indexes, which already exist for `IsCurrent`. |
| T2 | Financial rows cascade on delete: `BillingPayment` (invoice), `TenantFeatureAdjustment` (subscription), invoice lines; `BillingPlan → Version → Price` | One delete could erase money history | `Restrict` on every invoice, payment, adjustment and subscription FK. Catalog deletes allowed only for drafts. |
| T3 | `TenantId` on tenant rows has no FK to `Organization` | Orphaned rows are possible | Add the FKs |
| T4 | Two feature catalogs (contradiction #2) | Entitlement math cannot join adjustments to plan features | Unify (needs a decision) |
| T5 | The tenant filter returns **no rows** when no tenant is set. System-portal admins have `TenantId = null`. | Every platform screen must remember `IgnoreQueryFilters()`. Forgetting returns empty lists, not errors. | One explicit "platform scope" in the repository and a test that proves it |
| T6 | `Application` layer references EF Core (`IQueryable`, `IDbContextTransaction` in `IGenericRepository`) | Clean Architecture leak | Accept as a convention (it matches Suite360), but add `IUnitOfWork` for transactions and keep `DbContext` out of services |
| T7 | Secrets in source: `SystemUserSeeder.Password = "Billing@360"`, JWT key in `appsettings.json`, issuer and audience not validated, token accepted from `?access_token=` | Weak production posture | Read secrets from configuration or user-secrets, validate issuer and audience, limit query tokens to endpoints that need them |
| T8 | `X-Debug-TenantId` skips authentication in Development and sets the System portal | Safe only while `ASPNETCORE_ENVIRONMENT` is right | Remove it, or guard it with an explicit config flag |
| T9 | `ApplicationsSeeder` hard-deletes applications that are no longer in code | Fails once features reference them (Restrict) | Deactivate instead, as the gateway seeder does |
| T10 | Every seeder calls `Database.Migrate()` again, and `Program` migrates first | Startup cost. Migrations at startup are risky with more than one instance. | Migrate once. Consider a separate migration step in deployment. |
| T11 | `Program` logs EF's design-time `HostAbortedException` as Fatal | Noise during `dotnet ef` | Filter that exception |
| T12 | Global `dotnet-ef` tool is 8.0.19 and EF is 9.0.11. SDK is 10.0.400 with no `global.json`. | Tooling drift | Local tool manifest pinned to 9.x, plus `global.json` |
| T13 | 34 nullable warnings, `Class1.cs` placeholders | Hygiene | Fix in a small separate task |
| T14 | No git repository | No history, review or rollback | `git init` before the first code task |
| T15 | Invoice `Number` is unique, but there is no numbering strategy | Collisions or gaps under concurrency | PostgreSQL sequence with a format such as `INV-2026-000123` (format is a business decision) |

## 6. Missing requirements

These are questions to answer before the related phase. "Blocks" names the first phase that needs the answer.

| # | Question | Blocks |
|---|---|---|
| Q1 | Is this repo the replacement for billing inside Suite360, or a new product? Is any data migrated from Suite360? | Phase 0 |
| Q2 | Service boundary (section 3): auth between services, fail-open or fail-closed, entitlement caching, usage push or pull | Phase 4 |
| Q3 | Resolve contradictions 1–15 (section 4) | Phase 0.2 |
| Q4 | Can one plan bundle several products (Suites + TimeLinks)? Can one organization hold several subscriptions, one per product? | Phase 0.2 |
| Q5 | Period rules: calendar or fixed days, anchor day, month-end handling, timezone for "today" (UTC or the organization's) | Phase 3 |
| Q6 | Rounding per currency, and whether tax is ever in scope | Phase 1.3 |
| Q7 | Trials: card required? What happens when a trial ends unpaid? PastDue grace days? Dunning retries? | Phase 5 |
| Q8 | Cancellation, refunds and credit notes. Is unused upgrade credit really forfeited when payable is negative? | Phase 7 |
| Q9 | Who creates the organization inside each product, and when? | Phase 2 |
| Q10 | Which Vue apps are needed (system admin, organization portal, client)? Is the existing Suite360 admin UI ported or rebuilt? | Phase 9 |
| Q11 | Audit trail requirements beyond the snapshot columns | Phase 1 |
| Q12 | Is Docker available locally and in CI for PostgreSQL integration tests? | Phase 0.1 |

## 7. Architectural decisions (proposed)

| Decision | Choice | Why |
|---|---|---|
| Layers | Keep Core → Application → Infrastructure → WebApi | Already in place and consistent |
| Domain logic | Pure calculators (`BillingPricing`, `BillingPeriod`, `Proration`) plus state-transition methods on entities (`TenantSubscription.Supersede()`, `BillingPlanPrice.Deactivate()`) | The rules ("never edit a published price", "only Trialing/Active/PastDue can be current") hold in one place and can be unit-tested without a database. Services orchestrate and persist. |
| Time | Inject `TimeProvider` | Period, trial and proration logic must be testable at fixed dates |
| Concurrency | `xmin` tokens plus filtered unique indexes | Real protection on PostgreSQL (T1) |
| Idempotency | Unique `(GatewayCode, ExternalEventId)`, unique payment idempotency key, status checks inside the transaction | Duplicate webhooks become no-ops |
| Cross-service events | Transactional outbox plus background dispatcher | Product notifications are never lost or sent for a rolled-back change |
| Background jobs | Hangfire with PostgreSQL storage (decided and built 2026-12-20); email keeps its hosted service. | Sweeps, overdue and expiry checks, outbox delivery |
| Money | `decimal(18,2)` plus `Currency`. Round once, at the line level, with one helper. | Totals match their lines on every invoice |
| Tests | `Billing.UnitTests` (xUnit, no DB). `Billing.IntegrationTests` (`WebApplicationFactory` and Testcontainers PostgreSQL). | Filtered indexes, jsonb and `xmin` behave differently in SQLite or the InMemory provider, so integration tests need real PostgreSQL |

## 8. Roadmap

One module per task. Each task ends with `dotnet build` and both test suites green, and updates `Status.md`. Old task numbers are in brackets.

### Phase 0 — Foundation (no business features)

| Task | Deliverable | Tests |
|---|---|---|
| 0.1 Repo and test harness | `git init`, `global.json`, local `dotnet-ef` 9.x, two test projects, one smoke test each, CI-ready build script | Smoke: app starts, `/health` returns 200 against Testcontainers PostgreSQL |
| 0.2 Model corrections | Apply Q3 decisions: unify the feature catalog, align enums, `xmin`, Restrict on financial FKs, `TenantId` FKs, cash payment fields. Regenerate the migration (no production data yet). | Integration: second current subscription fails, second current version fails, second active price fails, deleting an invoice with payments fails |
| 0.3 Security baseline | Secrets from configuration, issuer and audience validation, debug header guarded, platform scope helper (T5) | Integration: tenant isolation, platform scope sees every organization, a tenant cannot read another tenant |

### Phase 1 — Catalog (system admin)

| Task | Deliverable |
|---|---|
| 1.1 Regions, countries, gateways [00] | CRUD API. Gateway removal blocked while a price uses it. |
| 1.2 Feature catalog | `ApplicationFeature` CRUD and seed per application |
| 1.3 Pricing calculator [04] | `BillingPricing`, `Proration`, rounding. Pure code, every worked example in task 04 as a unit test. |
| 1.4 Plans and versions [09] | Create plan with draft version, edit draft, publish (flips `IsCurrent`), clone to new draft. Published versions rejected for edit. |
| 1.5 Plan prices [04, 09] | Add, deactivate-and-insert, gateways must be enabled on the region, hard delete refused when referenced |
| 1.6 Unrestricted plan seed [03] | Locked internal plan |
| 1.7 Presentation | Card editor API (can follow later) |

### Phase 2 — Organizations

| Task | Deliverable |
|---|---|
| 2.1 Organization create [15] | Organization, detail, settings and owner user in one transaction. Billing country required. |
| 2.2 Product links | Store and validate the Suites, TimeLinks and Mattermost org ids (depends on Q9) |

### Phase 3 — Subscriptions

| Task | Deliverable |
|---|---|
| 3.1 Billing period calculator | `BillingPeriod` (Q5), unit-tested across month ends and leap years |
| 3.2 Assign and change plan [09] | Supersede-and-insert, history kept, `IsCurrent` flip in one transaction, explicit price change |
| 3.3 Default organization subscription [03] | Unrestricted plan attached to the default organization |

### Phase 4 — Entitlements and product integration

| Task | Deliverable |
|---|---|
| 4.1 Entitlement service [05] | Limits from the current version, plus active adjustments, plus overrides |
| 4.2 Service API and auth | Service-authenticated entitlement endpoint for products |
| 4.3 Usage reporting [07] | Usage endpoint or pull, `UsageCounter`, reconcile job |
| 4.4 Change notifications | Outbox and dispatcher. Products update owner permissions [15]. |

Enforcement [06] is implemented in each product, against 4.2.

### Phase 5 — Invoicing and payments [10]

| Task | Deliverable |
|---|---|
| 5.1 Invoice builder | Lines, snapshots, numbering (T15), renewal math (6000 + 1000 = 7000) |
| 5.2 Cash payments | Record payment, receipt fields, Paid activates the subscription |
| 5.3 Lifecycle job | Overdue, Expired, PastDue, Canceled after grace |
| 5.4 Stripe checkout | Instant checkout for the calculated amount |
| 5.5 Webhooks | Signature check, idempotent processing |
| 5.6 Polar checkout | Same contract as Stripe |

### Phase 6 onwards

| Phase | Content |
|---|---|
| 6 | Feature adjustments: mid-cycle users, boards and projects, activated on Paid [11] |
| 7 | Upgrades with prorated credit, scheduled downgrades [12] |
| 8 | Organization billing API: subscription, history, entitlements, invoices [08] |
| 9 | Vue frontend: system admin catalog and organizations first, then the organization billing page [13] |
| 10 | External product linking, paused [14] |

### Critical path

0.1 → 0.2 → 1.3 → 1.4 → 1.5 → 2.1 → 3.1 → 3.2 → 4.1 → 5.1 → 5.2. That is the smallest version that can bill a customer in cash. Card payments, adjustments and upgrades build on it.

## 9. First task

Task **0.1 Repo and test harness**. It changes no business rule and depends on no open question except Q12 (Docker). Task 0.2 waits for the answers to Q3 and Q4.
