# Billing — Decisions and Task Roadmap

Date: 2026-12-05
Supersedes the recommendations and roadmap in [ArchitectureAssessment.md](./ArchitectureAssessment.md) §4, §7 and §8 wherever they differ. The findings in that document still stand.
The old `tasks/00`–`15` files describe Suite360 and are kept for reference only.

## 1. Decisions

### Product scope

- This service replaces Suite360 billing. It is the single billing service for every current and future application (Suites, TimeLinks, Mattermost, and later ones).
- Billing owns organizations, plans, subscriptions, invoices, payments and users.

### Users

- One `User` table for everyone:
  - **System users** (`Portal.System`, no organization) are the admins of this billing application. They log in, build plans and create other admin users.
  - **Organization users** belong to one organization and are shared across applications.
- `UserApplicationAccount (UserId, ApplicationId, ExternalUserId, IsActive, CreatedAt)` records each application's user id. Unique `(ApplicationId, ExternalUserId)` and `(UserId, ApplicationId)`. No column per application.
- A person who uses several applications counts as **one seat**.
- An admin user's email is unique **including soft-deleted users** (decided 2026-12-05). A deleted admin's email cannot be used to create another admin, which avoids two records for the same person. Bringing such a person back needs a "restore deleted admin" task (not planned yet).

### Organizations

- `OrganizationApplication (OrganizationId, ApplicationId, ExternalOrganizationId, ProvisionedAt)` replaces `SuitesOrganizationId`, `TimeLinksOrganizationId` and `MattermostOrganizationId`.

### Features

- `ApplicationFeature`: the seeded feature catalog of each application.
- `BillingPlanFeature`: a feature included in a plan.
- `BillingFeature` is removed. Everything that pointed at it points at `ApplicationFeature`.

### Plan structure

```text
BillingPlan                     Code, Name, Description, Interval (Monthly|Yearly), IsPublic, IsActive
 └─ BillingPlanVersion          VersionNumber, TrialDays            (only version 1 for now)
     ├─ BillingPlanApplication  ApplicationId, SortOrder
     │   ├─ BillingPlanFeature  ApplicationFeatureId, IsEnabled, Quantity,
     │   │                      MaxAdditionalQuantity, IsAdjustable, SeatBillingModel (users only)
     │   ├─ BillingPlanLine     Text, IsHighlighted, SortOrder        bullet points per application
     │   └─ BillingPlanPresentation (kept)
     └─ BillingPlanPrice        Region, Currency, Amount, IsActive    one active per region
         ├─ BillingPlanPriceGateway
         └─ BillingPlanPriceFeatureExtra   BillingPlanFeatureId, ExtraUnitAmount
```

- The billing interval lives on **`BillingPlan`** and is removed from the price. `Quarterly` is removed.
- Only **version 1** is created per plan for the next 6–7 months. The version table stays for later.
- Prices are per region. Each price lists the gateways that may collect it, and those gateways must be enabled on that region.

### Seats

- Seats are the mandatory `users` feature.
- "Minimum seats" (per-seat plans) and "Included seats" (bundle plans) are labels on the admin screen only. Both are stored as `users.Quantity`.
- "Additional seats" is stored as `MaxAdditionalQuantity`.
- The seat model stays (per seat and bundle).

| Model | `Quantity` | User limit | Bill per period |
|---|---|---|---|
| Per seat | Minimum seats | Quantity + additional seats | Amount × max(Quantity, seats in use) |
| Bundle | Included seats | Quantity + additional seats | Amount + max(0, seats − Quantity) × extra seat price |

### Billing period

- A period renews on the same date the next month, or the last day of that month when the date does not exist.
- The schedule is always counted from the start date: 31 Jan → 28 Feb → 31 Mar → 30 Apr.
- Yearly works the same way, one year at a time; 29 Feb becomes 28 Feb.
- Proration uses the actual number of days in the current period.

### Subscription snapshot

- When a subscription is created, every plan application, feature, limit and extra price is copied into the subscription's own tables (`TenantSubscriptionApplication`, `TenantSubscriptionFeature`).
- Entitlements, usage counting and invoices read **only** from that copy, never from the live plan.
- An admin may change a plan at any time. Existing subscriptions are not affected until renewal, when the copy is rebuilt from the current plan.
- Plan-change notices: the comparison design is agreed (subscription copy against current plan, differences shown in the organization admin portal, no email). The "Notify subscribers" toggle is **off for now**, and changes apply silently at renewal.

### Money records

- Invoices, invoice lines, payments, subscriptions, adjustments, subscription changes and webhook events are **never deleted**.
- Two layers enforce this: `Restrict` foreign keys in the database, plus a guard in `SaveChanges`.
- Corrections are made through status (Voided or Cancelled).

### Payments

- **Cash gateway** = offline payment (bank transfer or cash in hand). The admin records it manually: amount, date, method, reference or receipt number, notes, attachment, and who recorded it.
- `PartiallyPaid` exists. For now the admin must record the **full** amount; partial payments come later.

### Statuses and invoice lines

- **Subscription status:** Pending, Trialing, Active, PastDue, Canceled, Superseded. Only Trialing, Active and PastDue can be current.
- **Invoice status:** Open, Overdue, PartiallyPaid, Paid, Expired, Voided, Cancelled.
- **Invoice line:** `LineType` (Plan, ExtraSeats, ExtraFeature, UpgradeCharge, UpgradeCredit, Manual), `ApplicationId?`, `ApplicationFeatureId?`, Description (copied at issue), Quantity, UnitAmount, LineTotal, PeriodStart, PeriodEnd, `TenantFeatureAdjustmentId?`, SortOrder.

### Technical

- Optimistic concurrency uses PostgreSQL `xmin`, replacing the `byte[] RowVersion` columns.
- The JWT issuer and audience are validated.
- `X-Debug-TenantId` is removed.
- The access token may also arrive in the `?access_token=` query string or the `X-Authorization` header. Both are needed and stay.
- Integration tests run against real PostgreSQL through Testcontainers. Docker is available.

### Parked

- Scope of extra purchases (one seat price for the whole organization vs per plan-application feature), and the application that owns the shared `users` feature.
- Partial payments.
- Plan-change notifications by email.

## 2. Task rules

- One task = one module. Each task ends with `dotnet build` and all tests green.
- Each task adds unit tests for its logic and integration tests (API + PostgreSQL) for its endpoints.
- No task starts without approval. A task that touches an open question waits for the answer.

## 3. Tasks

### Foundation

| # | Task | Done when |
|---|---|---|
| T01 ✅ 2026-12-05 | Git repository, `global.json`, local `dotnet-ef` 9.x, `Billing.UnitTests` and `Billing.IntegrationTests` (Testcontainers PostgreSQL), a test helper that logs in and returns a token | Smoke tests: app starts, `/health` returns 200, seeded admin can log in |
| T02 ✅ 2026-12-05 | Auth hardening: validate issuer and audience, remove `X-Debug-TenantId`, seeded admin password and JWT key from configuration, filter EF's design-time `HostAbortedException` | A token with the wrong issuer or audience gets 401. The debug header no longer bypasses login. |

### Admin users (system portal)

| # | Task | Done when |
|---|---|---|
Agreed flow: the admin creates a user, whose status is **pending**. The user receives an email with a link, opens it and sets a password. Only then does the account become active, with its role and permissions. Deleting an admin is a soft delete.

| # | Task | Done when |
|---|---|---|
| T03 ✅ 2026-12-05 | Email sending: `IEmailOutbox` (saved in the caller's transaction) and `IEmailSender` in Application; `EmailOutbox` table, MailKit SMTP sender and a background worker (claims rows with `FOR UPDATE SKIP LOCKED`, 3 attempts, exponential back-off) in Infrastructure; shared HTML layout; Mailpit for local development and tests | Tests deliver through the outbox to Mailpit; a failing email is retried, then marked Failed |
| T04 ✅ 2026-12-05 | List and get admin users: `POST /api/admin/users/list` (paginated, search by name/email/phone, filter by status, sort by a fixed set of columns) and `GET /api/admin/users/{id}` | Only `Portal.System` users. Users with status `Deleted` hidden (the `User` table has no `DeletedAt` yet; T09a decides). Requires `read_users`. Client-chosen search/filter columns are ignored so secrets cannot be queried. |
| T05 ✅ 2026-12-06 | Create admin user and send the invitation | Status pending. Role stored. Single-use token stored **hashed** with an expiry. Email unique across the **whole system** (not per tenant); duplicates rejected, even when the email belongs to a soft-deleted admin. A pending user cannot log in. Requires `create_users`. Done: `POST /api/admin/users`, `GET /api/admin/roles` (`read_users`), `GET /api/admin/users/email-taken?email=` (`create_users` or `read_users`; answers only `taken`, for checking the email field while typing); link lasts 7 days and opens `{AdminPortal:Url}/accept-invitation?token=…` (page in T06); single-use codes live in `UserActionTokens` (purpose, hash, expiry, used/revoked, who sent it), shared later by password reset and email change; unique index on a generated lower-case email column; only a super admin can give a super role. Emails are Razor templates (`Infrastructure/Emails/Templates/*.razor`, rendered by .NET's `HtmlRenderer`): services queue a model through `IEmailService`, never HTML. 403s share one `ForbiddenException` body. |
| T06 ✅ 2026-12-06 | Accept invitation: set password from the link | Valid token → password set, status Active, role permissions apply, token consumed. Expired or reused token rejected. Done: public `GET /api/auth/invitation?token=` (first name, email, expiry) and `POST /api/auth/invitation/accept`; a bad link answers 400 type `InvitationLink`, key `Invalid` / `Expired` / `Used` / `Replaced`. Password: 8–128 characters, not the email, not a common password (`PasswordPolicy`, reused by T09b). After accepting, the admin signs in on the sign-in page (no automatic sign-in). Other open invitations are cancelled; parallel accepts activate once. |
| T07 ✅ 2026-12-06 | Resend or cancel an invitation | A new token invalidates the old one. Done: `POST /api/admin/users/{id}/invitation/resend` (new 7-day link, older links answer `Replaced`, works after expiry, 1-minute cooldown) and `DELETE /api/admin/users/{id}/invitation` (deletes the never-joined admin and their tokens, so the email is free again). Both need `create_users`, only while Invited; deleted or non-admin users get 404. |
| T08 ✅ 2026-12-06 | Update an admin user's profile | Name, title, phone, colour, time zone. Allowed while the admin is Locked. Email can be changed only once the status is no longer pending, and must stay unique system-wide. Done: `PUT /api/admin/users/{id}` (`update_users`). An email change takes effect at once and the old address gets a notice. Only a super admin can edit a super admin (403 otherwise). Colour comes from a fixed palette of 8 (`AvatarColors`); new admins get one automatically. Role changes are not part of this task. |
| T09 ✅ 2026-12-06 | Lock and unlock an admin user | Sessions revoked at once. You cannot lock yourself or the last active owner. A locked admin shows Unlock instead of Lock; Edit profile and Delete stay available. Super admins (user or role `IsSuper`) cannot be locked. Lock sets `LockReason = LockedByAdmin` and `LockedAt`; unlock clears both and resets `FailedLoginCount`. Done: `POST /api/admin/users/{id}/lock` and `/unlock` (`update_users`). Only an Active admin can be locked (an Invited one is cancelled instead); the "last active owner" rule is covered because owners can't be locked at all. |
| T09a ✅ 2026-12-06 | Soft-delete an admin user | `DeletedAt` set, sessions revoked, hidden from lists, cannot log in. You cannot delete yourself or the last owner. A locked admin can be deleted without unlocking first. Done: `DELETE /api/admin/users/{id}` with new permission `delete_users`. Status `Deleted` stays the switch every check uses; `DeletedAt` and `DeletedBy` are recorded for audit. Open codes are cancelled; the email stays taken. Super admins (Owners) can't be deleted at all, which covers the last-owner rule; an Invited admin is cancelled instead (T07). |
| T09b ✅ 2026-12-06 | Passwords: change your own, forgot-password email | Old sessions revoked after a change. The reset request always answers the same way, whether or not the email exists. The reset link works once, expires after 1 hour, and a newer link cancels older ones. Resetting the password does **not** unlock a locked account. Done: `POST /api/auth/password/forgot` (always 200; Active → reset link, Locked → "ask an Owner to unlock" email, Invited → "use your invitation" email, unknown/deleted/non-admin → nothing; at most one email per address per minute), `GET`/`POST /api/auth/password/reset` (ends every session, keeps a locked account locked; link problems answer type `ResetLink` with key Invalid/Expired/Used/Replaced) and `POST /api/admin/account/password` (keeps this session, ends the others; a wrong current password counts towards the 5-try lockout). A "password changed" notice follows a change or reset. Session tokens now carry a unique `jti`, so two sign-ins in the same second are separate sessions. |
| T09c ✅ 2026-12-06 | System roles and permissions: a paginated, searchable role lookup for dropdowns (`POST /api/admin/roles/lookup`: id, name, description; replaces T05's `GET /api/admin/roles`); create a role; edit a role and its permissions; delete a role | New permissions `create_roles`, `read_roles`, `update_roles`, `delete_roles`. The Owner role (`IsSuper`) cannot be edited or deleted. Nobody can edit or delete the role they hold. A role that still has users cannot be deleted. A child permission needs its parent (the UI only lets you tick a child once its parent is ticked; the API rejects a child without its parent). Permission changes apply on the next request; nobody is signed out. Done: `POST /api/admin/roles/lookup` (id, name, description, isSuper; paged, searchable; `read_roles` or any of `read_users`/`create_users`/`update_users`), `POST /api/admin/roles/list` (with user and permission counts, deleted admins not counted), `GET /api/admin/roles/{id}`, `GET /api/admin/permissions` (grouped by page with parents), `POST`/`PUT`/`DELETE /api/admin/roles`. Role names are unique per portal ignoring case (index `IX_Roles_Portal_Name_Lower`). Deleting a role unlinks deleted admins who had it. |
| T09e ✅ 2026-12-06 | Change an admin's role; filter the admin list by role | Needs `update_users`. Nobody can change their own role. Only a super admin can give a super role (Owner) or change a super admin's role, so a super admin always remains. The new permissions apply on the next request; nobody is signed out. Done: `PUT /api/admin/users/{id}/role` (`{ roleId }`; Invited, Active and Locked admins; a deleted or unknown admin is 404; a role from another portal is refused with key `RoleId`; the role row is share-locked so it can't be deleted mid-change) and `filters.roleId` on `POST /api/admin/users/list` (for the role page's "Admins with this role"; an unreadable id finds nobody). |
| T09d ✅ 2026-12-06 | Lock an account after too many failed sign-ins. `User.FailedLoginCount`, `LockedAt`, `LockReason` (`TooManyAttempts`, `LockedByAdmin`); counted in one atomic `UPDATE`; locked sign-in answers **423** with error type `AccountLocked` and the reason in `key` | After 5 failed attempts in a row the account is locked permanently (an admin unlocks it, T09); the counter resets on a successful sign-in. Users whose role is `IsSuper` are never locked, automatically or by hand. A locked user who signs in gets a distinct "account locked" response so the portal can show the Account locked screen. Flow: wrong password on tries 1–4 → stay on Sign in with "didn't match"; the 5th wrong password, any later try, and an account an owner locked by hand → Account locked screen. |

### Frontend (admin portal)

Vue 3 + TypeScript + Vite in `FrontEnd/`, UI from shadcn-vue (Tailwind CSS 4, Reka UI). Frontend tasks are separate from backend tasks; each backend feature gets its screen in the next F task. Each ends with type-check, unit tests and build green.

| Task | Scope | Done when |
|---|---|---|
| F01 ✅ 2026-12-05 | Project setup: Vite, TypeScript, Vue Router, Pinia, axios, Tailwind, shadcn-vue, Vitest; dev proxy to the API; shared API client (token, response unwrapping, `ApiError`, 401 hook); start page that checks `/health` | Start page shows the API online through the proxy |
| F02 ✅ 2026-12-06 | Admin login, layout with navigation, logout; session kept across reloads; 401 returns to login | Log in as the seeded admin and log out |
| F02a ✅ 2026-12-06 | Sign-in errors in red; Account locked screen (on a 423 from sign-in, with the two reasons) | Five wrong passwords show the Locked screen; a later try shows it again |
| F03 ✅ 2026-12-06 | Admin users list page (T04): search, status filter, paging | The list matches the API |
| F03a ✅ 2026-12-06 | Shared components: page, card, alert, empty state, form field, password input, avatar (photo or initials), status dot and badge with five status tones, `DataTable` (columns, sorting, loading, phone layout, opt-in row selection), filters (`FilterSelect`, opt-in `MultiFilterSelect`), `SelectionBar`, `useListPage`, `useTableColumns`; the admin users list API accepts several statuses | All pages use the shared components; Admin users looks and works as in F03 |
| F04 ✅ 2026-12-06 | Roles and permissions pages (T09c/T09e): roles list with search and pagination; create role; view/edit role with permission picker (parent/child logic, copy from another role, select/clear all); admins with the role; delete role dialog; sidebar highlights the active section | All screens match the approved canvas designs; type-check, tests and build green |
| F05 ✅ 2026-12-06 | Admin user detail page (T04–T09e): view profile, inline edit with colour picker, change role dialog, lock/unlock, delete, resend/cancel invitation; admin users list rows now link to the detail page | All states (Active, Locked, Invited, your own account) designed and built; 154 tests, type-check green |

### Model corrections (one migration each; no production data yet)

| # | Task |
|---|---|
| T10 | Interval moves to `BillingPlan`, `Quarterly` removed, active-price uniqueness becomes (version, region) |
| T11 | Remove `BillingFeature`; adjustments, overrides and extras point at `ApplicationFeature` or `BillingPlanFeature` |
| T12 | `BillingPlanApplication` and `BillingPlanLine`; features and lines move under the plan application |
| T13 | Seats become the `users` feature (`Quantity`, `MaxAdditionalQuantity`, `SeatBillingModel`); version seat columns removed |
| T14 | `xmin` concurrency replaces `RowVersion` |
| T15 | Restricted deletes and the `SaveChanges` guard for money records |
| T16 | `OrganizationApplication` replaces the per-application organization columns |
| T17 | `UserApplicationAccount` |
| T18 | Final status enums, new invoice line structure, cash payment fields |
| T19 | Subscription snapshot tables |

### Pure logic (unit tests only)

| # | Task |
|---|---|
| T20 | `BillingPeriod`: same-date renewal with month-end clamping, days in period |
| T21 | `BillingPricing`: per seat, bundle, proration, rounding per currency |
| T22 | Plan-change comparison: subscription copy vs current plan → list of differences |

### Catalog APIs (system portal)

| # | Task |
|---|---|
| T23 | Regions and billing countries |
| T24 | Gateways and region gateways |
| T25 | Application features (read and seed per application) |
| T26 | Plan create and edit: basics, interval, version 1 |
| T27 | Plan applications, features and lines |
| T28 | Plan prices per region, gateways and feature extras |
| T29 | Unrestricted internal plan seed |

### Organizations

| # | Task |
|---|---|
| T30 | Organization create: organization, detail, settings, owner user |
| T31 | Organization applications (link to each product's organization) |
| T32 | Organization users and their application accounts |

### Subscriptions, entitlements and enforcement

| # | Task |
|---|---|
| T33 | Create a subscription with its snapshot |
| T34 | Renewal rebuilds the snapshot |
| T35 | Entitlement service (limits from the snapshot plus active extras) |
| T36 | Seat enforcement when creating an organization user |
| T37 | Service-to-service authentication for applications |
| T38 | Entitlement endpoint for applications (each product enforces module features against it) |

### Invoicing and payments

| # | Task |
|---|---|
| T39 | Invoice numbering |
| T40 | First invoice on subscription create (cash path) |
| T41 | Record cash payment (full amount only); Paid activates the subscription |
| T42 | Daily lifecycle job: Overdue, Expired, PastDue |
| T43 | Renewal invoice |

### Later (to be broken down when reached)

Card checkout (Stripe, then Polar) and webhooks; mid-period extra purchases; upgrades and scheduled downgrades; plan-change notices; organization billing portal API; Vue frontend; external product linking (paused).
