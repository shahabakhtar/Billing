# Billing and Company Suits: how they work together

**Date:** 2026-12-19
**Status:** Partly built. Each remaining step needs approval before it is built.

## Built (2026-12-19)

- **Suits:** the three tables below. The sync of 2026-12-20 fills two of them.
- **Suits:** `GET /api/integrations/billing/organizations/{id}/usage`, counted from the real rows at that moment.
- **Signed requests** (billing to Suits; the other direction since 2026-12-20). `X-Timestamp` and `X-Signature` (HMAC-SHA256 over the timestamp, method, path and body); refused after 5 minutes. The same secret goes in `Products:Suites:SigningSecret` (billing) and `Billing:SigningSecret` (Suits), never committed. Billing also needs `Products:Suites:BaseUrl`.
- **Billing:** the fit check at renewal. It runs only for organizations with a Suits row in `OrganizationApplications`, and nothing creates that row yet.

## Built (2026-12-20)

**Billing:** `GET /api/integrations/suites/organizations/{suitesOrganizationId}/subscription`, signed the same way with the same secret. It returns the billing organization and subscription ids, plan name, status, period dates, and every Suites feature with its on/off state and limit.

- An organization not linked to billing, or that never had a subscription, gets a success with no data, never a 404. A wrong address must not look like "not linked", which means unlimited access.
- A cancelled subscription is still returned, with status Cancelled.
- The limit is the included quantity plus the Active extras. Extras waiting for payment do not count.
- On the unrestricted plan every feature is on and unlimited, even one disabled for everyone.
- On other plans, a feature disabled for everyone stays on and carries the message and end time. It also does when its parent is the disabled one.
- Every feature is off when the plan does not include Suites, or when the link or the application is inactive.

**Suits:** a sync that copies this into `TenantSubscriptions` and `TenantFeatures`, at startup and once a day.

- One Hangfire job per organization, so a failed one is retried without holding up the others.
- It needs `Billing:BaseUrl` (billing's address) and `Billing:SigningSecret`. If either is empty, the sync is off.
- If billing no longer knows an organization, its row stays as it is and a warning is logged.
- Only the features billing sends are changed, so Rota stays as it is.

**Not built:** nothing enforces the limits, the access rules or the 7-day rule yet, and `TenantFeatureUsages` is still not filled. Until the "changed" webhook exists, a change in billing can take up to a day to reach Suits.

## Decisions (2026-12-19)

1. Company Suits keeps its own copy of the plan limits and counts its own usage. Billing decides the limits; nobody edits them in Suits.
2. Billing stores no counts. It asks Suits for the current usage when it needs it: when an admin changes an organization's plan, and at renewal.
3. An organization is created in Suits only if its plan includes Suits.
4. Users in use = active users plus pending invitations.
5. Every project and every board counts, archived ones too. This may change later.
6. An organization with no subscription has unlimited access, and the 7-day rule does not apply to it. These are today's organizations; they are linked later.
7. A renewal that does not fit cancels the subscription.
8. Tables in Suits are named `Tenant...`, like the rest of that application. The existing `TenantFeature` table is extended, not replaced.
9. Linking existing Suits organizations to billing comes later.

## Who owns what

| | Billing | Company Suits |
|---|---|---|
| Plans, prices, subscriptions, invoices | Owns | Keeps a copy of the plan name, status and dates |
| Limits and which features are on | Owns | Keeps a copy and enforces it |
| Usage | Asks for it, stores nothing | Owns |
| Users, projects, boards | | Owns |

Neither application reads the other's database.

## Tables in Company Suits

`ApplicationFeatures` already exists (2026-12-19): the list of features, with the same codes as billing.

### `TenantSubscriptions` (new): one row per organization linked to billing

| Column | Type | Notes |
|---|---|---|
| `Id` | uuid | |
| `TenantId` | uuid | Unique |
| `BillingOrganizationId` | uuid | Unique |
| `BillingSubscriptionId` | uuid | |
| `PlanName` | text | |
| `Status` | int | Same values as billing: Trialing, Pending, Active, Grace, Unpaid, Cancelled |
| `PeriodStart`, `PeriodEnd` | date | |
| `SyncedAt` | timestamp | Last successful contact with billing, even when nothing changed. The 7 days count from here |

No row means unlimited access, so:
- A new organization from billing is saved together with its owner, subscription and features, in one transaction.
- A cancelled subscription keeps its row, with status Cancelled. It is never deleted.

The unmerged `Feature_Billing_SA` branch in Suits has an older class with the same name. Do not merge that branch on top of this one.

### `TenantFeatures` (exists, gets new columns): what the organization is allowed

| Column | Type | Notes |
|---|---|---|
| `TenantId`, `FeatureCode` | existing | Already unique together |
| `IsEnabled`, `DisabledAt`, `UpdatedAt` | existing | Meaning unchanged. Rota uses `DisabledAt` to keep past attendance correct |
| `IsUnlimited` | bool, new | Quota features only |
| `Limit` | int, null, new | Included quantity plus paid extras, as one number |
| `UnavailableMessage` | text, null, new | Set while an admin has disabled the feature for everyone in billing |
| `UnavailableUntil` | timestamp, null, new | Optional end of that |

A sync changes only the features billing sends. Rota is not in billing yet, so its row must stay as it is.

### `TenantFeatureUsages` (new): what the organization has used

| Column | Type | Notes |
|---|---|---|
| `Id` | uuid | |
| `TenantId`, `FeatureCode` | | Unique together |
| `Used` | int | Never below 0 |
| `UpdatedAt` | timestamp | |
| `RecountedAt` | timestamp, null | Last nightly recount |

Rows exist only for `users`, `projects` and `boards`. Usage is separate from the limits so that a plan change can never reset a count.

Example, on a plan with 10 users and 5 projects:

| FeatureCode | IsEnabled | Limit | Used |
|---|---|---|---|
| `users` | yes | 10 | 7 |
| `projects` | yes | 5 | 5 (a new project is refused) |
| `leaves` | yes | | |
| `jobs` | no | | |

## What counts as used

| Feature | Counted | Where |
|---|---|---|
| Users | `Employee.AccessStatus` is Active or Invited, and the employee is not deleted | Not the `User` table: one person can belong to several organizations |
| Projects | Every project of the organization, archived too | `Project` |
| Boards | Every board of the organization, archived too | `Board` |

## How counting works

1. Creating an item checks the limit and adds 1 in the same database transaction, in one update: add 1 only where `Used` is below `Limit`. Two people cannot both take the last slot.
2. Deleting a project, or removing or suspending a user, subtracts 1. Bringing a user back is checked like a new one.
3. A nightly job recounts the real rows and corrects `Used`.
4. Over the limit, only new items are refused. Nothing is hidden or deleted.

## Messages

| When | Direction | What |
|---|---|---|
| The plan includes Suits for the first time | Billing to Suits | Create the organization and its owner account. Retried until it works; repeating it creates nothing twice |
| Anything changes: plan, payment, extras, grace, expiry, cancellation, feature disabled | Billing to Suits | One signed webhook: "organization X changed", with a message id |
| An admin changes the organization's plan, or a renewal is due | Billing to Suits | "How much is used?" Suits answers with the current count of users, projects and boards |
| After that webhook, and once a day | Suits to billing | Read the full subscription and limits, then update `TenantSubscriptions` and `TenantFeatures` |

The webhook carries no limits. Suits always reads the latest, and syncs one organization at a time, so a late, repeated or lost message does no harm. Disabling a feature for everyone sends one message for the whole application, not one for each organization.

If the owner's email already exists in Suits, the organization is added to that person's account.

Billing saves the webhook in the same transaction as the change and sends it from a background job, the way it already sends email. Both directions use a key for each application and a signed request with a timestamp (T37).

## Fit check

Billing asks Suits for the usage, then compares it with the plan. A feature fits when its usage is within the included quantity plus the maximum extras (`BillingPricing.ExtraUnitsFor`, already built).

| | Admin changes the plan | Renewal |
|---|---|---|
| Within the included quantity | Allowed | Renews |
| Above it, but extras can cover it | Allowed once enough extras are chosen | Renews, and the extras are added to the invoice |
| Above the maximum extras | Refused, showing which limits do not fit | Subscription cancelled, reason "plan does not fit" |
| Suits does not answer | Not possible now, try again | Tried again later. Never cancelled for this reason |

- The check runs when the admin picks the plan, and again on submit, because usage can change in between.
- It is skipped when the new plan does not include Suits, or the organization is not linked to Suits.
- A counted feature that is switched off in the plan is not checked.
- Built for renewal (2026-12-19) and for changing or restarting a plan (2026-12-20). Both use `UsageExtras`, so they cannot disagree.
- A failed usage request is tried 2 more times (`SuitesClientRegistration`, Microsoft.Extensions.Http.Resilience on Polly): 4 seconds for each try, 15 in all. Refusals such as 401 and 404 are not tried again.
- When Suits does not answer, the Choose plan page says so and offers **Check again**. Submitting is refused until Suits answers.

## Access

| Subscription status | Access in Suits |
|---|---|
| Trialing, Active, Grace | Full, within the plan |
| Pending, Unpaid, Cancelled | Blocked. Data is kept |
| No `TenantSubscriptions` row (not linked to billing yet) | Unlimited |

Suits never ends a subscription by itself when `PeriodEnd` passes. Billing may have moved it to Grace.

When billing cannot be reached (only for organizations with a subscription):

| Time since `SyncedAt` | What Suits does |
|---|---|
| 1 day | Alerts the team |
| Up to 7 days | Works normally with the saved limits |
| After 7 days, period not over | Keeps working, but no new users, projects or boards |
| After 7 days, period over | Blocks access. Data is kept |

The check covers API calls, background jobs and the TimeLinks connection, not only the screens.

| Plan change | What happens |
|---|---|
| Suits is added | The organization is created in Suits, or access returns if it was there before |
| Suits is removed | Access is blocked. Data is kept |

## What this leaves open

- Warning the customer before a renewal that will not fit, so the cancellation is not a surprise (already planned with the notifications).
- **Boards cannot be deleted in Suits, only archived.** Archived boards count, so an organization at its board limit can only buy more or change plan.
- What a blocked organization sees. Suggested: sign-in and a billing message only.
- Whether trial limits are the full plan limits.
- Rota has to be added to billing before it can be sold in a plan.

## Suggested build order

1. T37: keys and signed requests between the applications. Built, both directions.
2. T35 (limits only) and T38: billing returns an organization's subscription and limits. Built 2026-12-20.
3. Suits: the tables and the sync. Built 2026-12-20.
4. Billing: create the organization in Suits when the plan includes it.
5. Billing: the "changed" webhook.
6. Suits: switch features off, starting with one such as Leaves.
7. Suits: usage counts and limits for users, projects and boards, and refusing new items over the limit.
8. ~~Billing: the real fit check when changing plan (T46).~~ Built 2026-12-20.
9. Link existing organizations.
