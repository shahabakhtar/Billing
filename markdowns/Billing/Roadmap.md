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
- ~~A person who uses several applications counts as one seat.~~ Superseded 2026-12-07: **users are separate per application for now.** Each application in a plan has its own `users` feature and limit; a person who uses Suites and TimeLinks takes a seat in each. Shared users (one pool for the plan) may be added later as a per-plan choice; the structure allows it (a shared feature under a Platform application).
- **Plans are bundles** (decided 2026-12-07): a plan contains one, two or three applications. There is no à la carte.
- **Every move between plans is a plan change**, with no upgrade/downgrade distinction. **The old plan keeps running until the new plan's invoice is paid** (changed 2026-12-14; was "applies immediately"). Unused days of the old plan are credited (see "Changing plan").
- Data of an application dropped by a plan change is kept and hidden, and returns if a later plan includes that application. The subscription stays active, but the organization's users **cannot sign in to an application that is not in their subscription**.
- Not paying: data is kept; once the due date passes unpaid the subscription is Cancelled (reason: not paid) and there is no access (decided 2026-12-15; replaces Pending for 30 days).
- Closing an organization on request: data is kept until a retention period (or kept indefinitely; to be decided). Separate feature, not designed yet.
- Possible later: a separate credit (e.g. a credit note) for the unused days of the old plan. It is never prorated into the new plan's price.
- Switching between plans with different applications is a plan change: the new subscription's snapshot lists the new applications; access to an application the organization leaves is closed but its data is kept. The fit check covers only the applications in the new plan.
- An admin user's email is unique **including soft-deleted users** (decided 2026-12-05). A deleted admin's email cannot be used to create another admin, which avoids two records for the same person. Bringing such a person back needs a "restore deleted admin" task (not planned yet).

### Organizations

- `OrganizationApplication (OrganizationId, ApplicationId, ExternalOrganizationId, ProvisionedAt)` replaces `SuitesOrganizationId`, `TimeLinksOrganizationId` and `MattermostOrganizationId`.

**Creating an organization (decided 2026-12-13):**

- Only admins of this portal create organizations here. **An admin must choose a plan** when creating one: the organization, its owner, its subscription and the first invoice are saved in one transaction. The database still allows an organization with no subscription, for sign-ups from products later.
- Offered plans: published, active, with an active **Cash** price in the organization's region (its country's region, else the default region); public and private. **Unrestricted** is offered only to **Owner** admins (the super role). Only Cash for now; Stripe and Polar come with card checkout.
- Permissions: `read_organizations` (list and organization page, with its subscription, invoices and users) and `create_organizations` (create with plan, subscription, first invoice and welcome email). Choosing the plan needs no plan permission.
- **Trial:** follows the plan with no admin choice: a plan with trial days starts Trialing and the first invoice is due on the trial end date; without one the subscription is Pending and the invoice is due that day.
- **Extras on the first invoice:** the admin may add extras (whole packs, within each feature's limit, full price). They are **usable only once the first invoice is paid**, also during a trial.
- **Owner:** an organization user (no role; the owner is `OrganizationDetail.OwnerUserId`) and the invoice payer contact. An existing organization user's email is reused (one person may own or belong to several organizations); an admin's email is refused. Organizations have no roles in billing; products manage their own.
- **Welcome email** to the owner: plan, applications and their limits, trial end, the first invoice's number, amount, due date and how to pay in cash, with the invoice attached as a **PDF**. No password link while organization users have nowhere to sign in.
- **Invoice PDF:** built with QuestPDF **on demand** from the invoice record (email attachment, later a download button); nothing stored.
- Required fields: name, country, owner first name, last name and email, company size, industry. Slug made from the name (`-2` when taken), never changed. Settings: currency from the region, UTC time zone, default formats.
- **Products, later (decided 2026-12-13):** the organization is created in every product (Suites, TimeLinks, Mattermost) whatever its plan, in the background with retries; the subscription decides access. Products call billing to read entitlements and report usage; a product sign-up (e.g. Suites) creates the organization here without a subscription, lists public plans that include that product, then subscribes through the same code as the admin.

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
     │   │                      MaxAdditionalQuantity, AdditionalQuantityStep, SeatBillingModel (users only, labels)
     │   └─ BillingPlanPresentation   pricing-card content per application
     └─ BillingPlanPrice        Region, Gateway, Currency, Amount, IsActive    one active per region and gateway
         └─ BillingPlanPriceFeatureExtra   BillingPlanFeatureId, ExtraUnitAmount   one per feature that sells extras
```

- The billing interval lives on **`BillingPlan`** and is removed from the price. `Quarterly` is removed.
- Only **version 1** is created per plan for the next 6–7 months. The version table stays for later.
- **Prices are per region and per gateway (decided 2026-12-10).** A price belongs to one region and one gateway attached to that region, for example Pakistan + Polar 5,000 and Pakistan + Cash 4,500. Every price in a region uses the region's currency, Cash included. Each price has its own extra-unit price for every feature, in every application of the plan, that sells extras (for example Pakistan + Polar: Suite360 extra user 300, TimeLinks extra user 250, Mattermost extra user 200).
- **The gateway decides the price (decided 2026-12-10).** The customer or admin chooses how to pay before the invoice is issued; the subscription copies that gateway's price and the invoice records the gateway. If an invoice is unpaid, an admin can issue it again for another gateway (the old one is Cancelled, "Payment method changed") and collect the payment there.
- **Renewal gateway (decided 2026-12-10):** a renewal is issued at an online gateway's price first (the first enabled online gateway in the region's checkout order that has a price). If no online gateway can be used, it is issued at the Cash price.
- **Plan stepper (decided 2026-12-11):** the admin builds a plan in steps, each saved into the draft: 1. basics (name, description, public); 2. billing model (interval, trial days, and the seat model: per seat or bundle, **one for the whole plan**); 3. applications and features; 4. prices per region and gateway with the extra prices. Screens are built only once the whole backend exists.
- **Deleting a draft plan (decided 2026-12-12):** a plan can be deleted only while it has never been published (one version, still a draft) and no organization has ever subscribed to it. It is removed for good with its applications, features, prices and any scheduled publish; its name and code can be used again. Needs the new `delete_plans` permission. Published plans are never deleted: they are switched off. No record of the deletion is kept until plan history is built.
- **Viewing a plan (decided 2026-12-12):** opening a plan shows it read-only at `/plans/:id`; **Edit** opens the stepper at `/plans/:id/edit` (needs `update_plans`). The page shows the details, billing, applications and features, prices as one table per region (a column per gateway, a row for the plan price and each extra), and, once published, the organizations whose current subscription is on the plan (searchable, newest first). On a published plan a price is changed, added, or switched off or on here, one at a time, with `update_plans`; on a draft prices are changed with Edit. Publish, schedule, switch the plan off or on (`publish_plans`) and delete a draft (`delete_plans`) are on this page too.
- **Whole-plan save (decided 2026-12-11):** creating and editing a plan sends the **whole plan** in one JSON: the basics, `rowVersion` (the concurrency check, renamed from `version` on every plan request and response) and `currentVersion` (trial days, billing model, applications with features, prices with extras). Reading one plan returns the same shape with names; the list returns a small `currentVersion` summary. A draft can be saved incomplete and shows as Draft; Publish lists what is missing. On a published plan the applications, features, billing model and interval can't change; a new region and gateway adds a price, a changed amount replaces the price (old row kept and linked), and a price left out of the JSON is not touched (switching a price off stays its own action). Left out (`null`), `currentVersion`, its applications or its prices are not touched. The step endpoints stay for now.
- **Stepper saving (decided 2026-12-11, changed 2026-12-12):** moving between steps never saves. **Next** checks the current step and can't move on while it has errors; **Back** and jumping to a step are always allowed. **Save changes** (top right, with "Unsaved changes") saves the whole plan once all four steps are valid: a new plan is created as a draft only then, a draft is replaced, and a published plan saves its basics and new or changed prices. On the last step **Publish** saves first if needed, then publishes; if the publish check fails, the plan stays a saved draft with the problems listed. **Schedule** also saves first. The step-by-step save endpoints stay in the API for now.
- **Plan prices, step 4 (decided 2026-12-11):** a draft saves all its prices at once; a published plan adds, changes and switches prices one at a time. A price may only use a region that is **active** and a gateway that is **attached and enabled** in that region (also when switching a price back on). Plan and extra-unit amounts are **0 or more**, in the currency's decimal places. Every feature that sells extras has exactly one extra price on every price. Changing an amount on a published plan keeps the old row (switched off) and adds a new row linked to it; running subscriptions keep their copy and **get the new amount at their next renewal**. Switching off the **last active price in the default region** of an active plan is **allowed after a warning** showing the plan's current subscriptions in that region.
- **Publishing (decided 2026-12-11):** needs the new `publish_plans` permission. A completeness check lists **every** problem at once, each with the step to fix (Basics, Applications, Prices): at least one application, each still active and with at least one included feature; every mandatory feature included; an active price in the default region; an extra price for every extra-selling feature on every active price. Prices in a switched-off region or for a gateway switched off in their region are **warnings only** (their countries fall back to the default region's price; a renewal falls back to another online gateway, then Cash). Publishing sets the version Published and the plan **active**; it can't be undone (switching the plan off is T28c). An admin can publish now or **schedule** a time in the future, at most 1 year ahead; the check must pass when scheduling. A scheduled draft can still be edited; a background job publishes it at its time (late runs catch up, never early) after checking again. If the check fails then, the plan stays a draft, the schedule is cleared, the reason is saved and the admin who scheduled it is emailed. Publishing by hand clears the schedule; the schedule can be changed or cancelled.
- **After publishing (decided 2026-12-11):** applications, features and the seat model are locked; changing them needs a new version (built later). Still editable: name, description, public or private, trial days (they apply to new subscriptions and renewals); prices can be raised or lowered, switched on or off, and prices for a new region or gateway can be added (with their extra prices); the whole plan can be switched on or off. A changed price keeps its old row, marked replaced, because subscriptions and invoices point to it.
- **Draft and publish (decided 2026-12-10):** a plan is never on sale half-built. It stays a **Draft** (version 1 Draft, plan inactive) while it is put together in steps, and is **published** only when it has a name, at least one application, at least one feature in each, a price in the default region (other regions optional), and an extra price for every feature that sells extras on every price.
- **Plan basics (decided 2026-12-10, code rule changed 2026-12-11):** plan names are unique. The code is the one the admin sends, stored in capitals, or else one made from the name (`Business Plus` → `BUSINESS-PLUS`). A **typed** code that any other plan already has is **refused**. A code made from the name takes the lowest free suffix when taken (`-2`, `-3`). On update, a blank code keeps the current one. Once any organization has subscribed, the code is locked. Running subscriptions keep their copy, so an edit applies from the next renewal. Plans are never deleted. Two admins saving the same plan: the later save is refused (`xmin` check). `GET plans/code-taken` answers whether another plan has a code.
- **Interval lock (decided 2026-12-10):** the interval can change only until the plan has any subscription; after that it is fixed, like a region's currency. For another interval, create another plan.
- **Switching a plan off (decided 2026-12-10):** an admin can always do it, after a confirmation that shows the effect:
  - unpaid invoices on the plan are **Cancelled** ("Plan switched off") and their subscriptions **Cancelled** (reason: stopped by admin) at once;
  - a subscription in its **trial**: its First invoice is **Cancelled**, the subscription Cancelled, and the organization's trial record (`TrialUsedAt`) is reset so it can try another plan;
  - paid, running subscriptions run to their cycle end; at renewal they are **Cancelled** (reason: stopped by admin) because the plan is inactive. Nothing is marked on the subscription, and the admin's reason stays only on the invoices that were cancelled (decided 2026-12-15; replaces `RenewalStoppedAt`). Switching the plan on again before the renewal lets it renew;
  - online payments in progress are marked Failed ("Plan switched off") and the gateway is told not to collect, once gateways are integrated. A payment that still arrives after the cancellation goes to the customer's balance (`CustomerBalanceEntry`) and is flagged for an admin;
  - switching the plan back on changes nothing already done: cancelled subscriptions and invoices stay as they are.
  - **Details (decided 2026-12-11):** only a published plan can be switched off or on; both need `publish_plans`. Switching off needs a **reason**, stored with "Plan switched off" on every invoice and subscription it changes. An unpaid **Extras** invoice on a paid (Active) subscription is Cancelled only (nothing granted); the subscription keeps running to its cycle end, marked will not renew. Switching back on must pass the publish check (problems block, warnings don't). A confirmation first shows the counts: trials ended, unpaid invoices and subscriptions cancelled, extras invoices cancelled, paid subscriptions that won't renew, payments marked failed.

### Unrestricted plan (decided 2026-12-13)

- One internal plan for our own use: **Unrestricted** (code `UNRESTRICTED`), private, yearly, 0 trial days, published and active.
- It includes **every application and every feature**, switched on; every quota feature, users included, is **unlimited**. New applications and features are added to it automatically; nothing is ever removed.
- Its only prices are **0 on Cash in every region**, in the region's currency; a new region gets one at once. No online gateway is priced.
- **Nobody can change it:** no edit (name and description included), no price change, no switching on or off, no publish or schedule, no delete. The server refuses every change; the screens show it read-only.
- Exceptions to other rules, for this plan only: it is updated in place although published (new applications and features); its price does not lock a region's currency (the price follows the currency); it is not counted in region or gateway price counts and warnings.
- **For later tasks:**
  - Entitlements (T35, T38): a subscription on this plan has every feature on and unlimited whatever its copy says, so new features work at once without changing the copy. A feature switched off for everyone (maintenance, incident) **stays on** for organizations on this plan.
  - Assigning it (T33, T46): through the normal plan-change flow by any admin with the plan permissions (no separate permission); the 0 invoice is marked paid automatically. Customers never see it.

### Seats

- Seats are the mandatory `users` feature.
- The seat model (per seat or bundle) is chosen **once per plan** (stored on the plan version, decided 2026-12-11) and applies to the users feature of every application in the plan.
- "Minimum seats" (per-seat plans) and "Included seats" (bundle plans) are labels on the admin screen only. Both are stored as `users.Quantity`.
- "Additional seats" is stored as `MaxAdditionalQuantity`.
- The seat model stays (per seat and bundle), but **only as a label** (decided 2026-12-09): both are billed the same way.
- **Unlimited (decided 2026-12-09):** a feature is made unlimited **in a plan** (`IsUnlimited` on the plan feature, copied to the subscription), never in the application catalog. Only **quota** features can be unlimited. Unlimited means no `Quantity`, no extras, and it always fits.

| Model | `Quantity` | User limit | Bill per period |
|---|---|---|---|
| Per seat | Minimum seats | Quantity + additional seats | Plan price + extra seats above Quantity (in packs) × extra seat price |
| Bundle | Included seats | Quantity + additional seats | Plan price + extra seats above Quantity (in packs) × extra seat price |

### Billing period

- **Decided 2026-12-09:** each period is computed only from its own start date; no billing anchor is stored.
- **Monthly:** next start = start + the number of days in the start's month: 31 or 30, and **February counts as 30**. Examples: 15 Jan → 15 Feb → 17 Mar → 17 Apr; 31 Jan → 3 Mar. The date moves after February; this is accepted.
- **Yearly:** next start = start + 365 days, or 366 when the year from the start contains a 29 February.
- **Stored end is the first day of the next period** (1 Jan → 1 Feb); screens and invoices show the last day (1 Jan – 31 Jan).
- **Days in a period** = end − start, so proration and credit use the period's real length (a period starting in February has 30 days).
- All dates are calculated in **UTC**.

### Subscription snapshot

- When a subscription is created, the plan is copied into the subscription's own tables (decided 2026-12-09), mirroring the plan's structure:
  - `SubscriptionPlanPrice`: one row per subscription (amount, currency, interval, region).
  - `SubscriptionPlanPriceFeatureExtra`: one row per feature that sells extras (extra unit amount; its currency is the price row's).
  - `SubscriptionPlanApplication`: one row per application in the plan.
  - `SubscriptionPlanFeature`: one row per feature of each application, **including features not in the plan** (`IsEnabled = false`), so the product can show them locked or hide them; that choice belongs to the product.
- Every copy row carries `TenantSubscriptionId` and `TenantId`, and the foreign keys include them, so a row can never point to another subscription's or organization's row.
- Rules the database cannot check (enforced when the copy is built): exactly one price row; an extra row exists if and only if the feature's `MaxAdditionalQuantity` > 0.
- Entitlements, usage counting and invoices read **only** from that copy, never from the live plan.
- **The copy changes only at renewal (decided 2026-12-15, T43b).** An admin may change a plan at any time; a running subscription keeps its copy until its next renewal, which refreshes it (see below). Invoices keep what was billed.
- **One subscription for all of its cycles (decided 2026-12-15, T43b).** A renewal does not create a new subscription: the same subscription is renewed in place. Its price copy (amount, currency, interval, region, extra unit prices) and feature rows are updated to the plan's **current version and price**, last cycle's extras get the status **Ended**, and the new cycle's extras are added. A new subscription is created only for a **plan change** or a **restart** (below). There is **no interval table**: the invoices are the record of each cycle (their dates, amounts, plan name, version and lines). `Renewed`, `ReplacedSubscriptionId`, `RenewalStoppedAt` and `RenewalStoppedReason` are removed. A renewal never grants a trial again. (Replaces the rule of 2026-12-09 that every interval is a new subscription.)
- **The plan can no longer be renewed when:**
  - the plan is inactive;
  - it has no current version;
  - it has no active price for the organization's region;
  - current usage does not fit the new limits;
  - the organization is deactivated;
  - or the running subscription's invoice was never paid and it was already Cancelled (see "Renewal and non-payment").
  
  Then no renewal is created: the current subscription is Cancelled at the cycle end and the customer must choose a new plan.
- **A private (not public) plan still renews.** Private plans can be assigned to an organization, so "not public" never blocks a renewal.
- **Renewal price:** taken for the **organization's current country** (decided 2026-12-09), like any new subscription.
- **Mid-cycle extras** are always priced from the running subscription's copy (`SubscriptionPlanPriceFeatureExtra`); a country change never affects them.
- Plan-change notices: the comparison design is agreed (subscription copy against current plan, differences shown in the organization admin portal, no email). The "Notify subscribers" toggle is **off for now**, and changes apply silently at renewal.

### Money records

- Invoices, invoice lines, payments, subscriptions, adjustments, subscription changes and webhook events are **never deleted**.
- Two layers enforce this: `Restrict` foreign keys in the database, plus a guard in `SaveChanges`.
- Corrections are made through status (Cancelled, with a reason).

### Payments

- **Cash gateway** = offline payment (bank transfer or cash in hand). The admin records it manually: amount, date, reference number (optional), notes, receipt file (optional), and who recorded it. There is no payment method field (decided 2026-12-14).
- `PartiallyPaid` exists. For now the admin must record the **full** amount; partial payments come later.

### Gateways (decided 2026-12-09)

- Gateways (Cash, Polar, Stripe) are defined in code and are **read-only** in the admin portal; a gateway can only be switched off in code.
- **Merchant of record** = the legal seller: on the card statement, responsible for sales tax/VAT and chargebacks. Polar is one; Stripe is a payment processor (we are the seller) and Cash is us. Stripe's flag was corrected to false.
- **Cash is attached to every region** automatically (new regions on create, existing ones at startup) and can never be detached or disabled. Admins with `record_payments` can always record cash.
- A region lists its gateways in **checkout order**. A gateway used by **any plan price in the region** (active or not) **cannot be detached, only disabled**. A gateway switched off in code cannot be newly attached; existing links stay and checkout hides it.
- A region may have **no online gateway**: Cash is always attached, so its plans can be priced for Cash only. The regions list warns **"No online gateway"** or **"No active online gateway"**.
- **Disable check (warning only, never blocks):** before disabling, the admin sees payments in progress on that gateway in the region, unpaid invoices in the region, renewals due in the next **14 days** (a setting later) and whether it is the region's **last online gateway**.
- **An invoice is not tied to a gateway:** the customer is offered the gateways enabled for their region at the moment they pay. With no online gateway, the invoice page says online payment is unavailable and to contact us to pay in cash.
- **Gateway confirmations are always processed:** a payment started before a gateway was disabled (or switched off in code) is still completed by the gateway's webhook. Region settings only decide what new checkouts offer.
- **Checkouts are one-off payments of the invoice amount** (no gateway-managed subscriptions or plan products), so a price that changes at renewal needs nothing synced to the gateway. Automatic card charging is not used for now; if added later, disabling a gateway must account for it.
- **Known gap:** gateways do not list supported currencies yet, so a gateway can be attached to a region whose currency it cannot charge (e.g. Polar, USD only). To add later.

### Mid-period purchases (decided 2026-12-07)

- Extra seats and priced extra features bought during a period are **paid before they are granted**.
- Each purchase gets its own invoice. The extra applies only once that invoice is Paid.
- Prorated by the days left in the period **on the day the invoice is issued**. Paying late does not recalculate it: the extra still ends with the subscription period, and the days lost are the customer's.
- An extras invoice still unpaid 1 day after issue expires, and nothing is granted (see "Extras invoices are short-lived").
- The next renewal invoice charges the extras at full price.
- Units are bought in steps of 1, up to `MaxAdditionalQuantity` (e.g. minimum 10 seats, up to 10 extra).
- Removing extras takes effect at the next renewal, with no refund for the current period.
- While a renewal invoice is still unpaid, extras are not sold separately: they are added to that invoice, which is cancelled and reissued as one full invoice (the old number stays, marked Cancelled).

### Plan changes and usage (decided 2026-12-07)

- An organization cannot move to a plan whose limits (`Quantity` + `MaxAdditionalQuantity`) are below what it uses now: users in use, and the quantity in use of each feature.
- The plan picker shows which limits don't fit (for example "You have 18 users; this plan allows at most 15").
- Adding or removing units during a period is allowed while it fits the subscription's current plan; changes apply at the next renewal.
- **At renewal every quantity feature is checked**, not only users: e.g. the number of projects in use must fit the current plan's projects limit (`Quantity` + `MaxAdditionalQuantity`).
- Users in use = **active** users only; deleted or deactivated users never count, at renewal or in the entitlement check.
- **At renewal (decided 2026-12-15)** the extras charged are what the customer **holds**, lowered automatically to what the plan now allows (the maximum, in whole packs of the step), or what their usage needs rounded up to whole packs if that is higher. Example: plan now 15 users + up to 10 extra, customer holds 5 extras and has 20 users → the plan plus 5 extra seats. A customer is never charged more only because the plan changed; only their own usage can raise it.
- If **usage** is above the current plan's limit at renewal (plan now 10 + 5 extra, customer has 20), the subscription cannot renew on that plan. Extras held above a lowered maximum never cause this: they are lowered, and the customer renews. The warning shown to the customer's admins before renewal ("this plan will no longer fit at your next renewal") is a separate feature, built with the notifications.
- In that case no renewal invoice is issued and the subscription is **Cancelled at the cycle end** with the reason **plan does not fit** (decided 2026-12-15; was "goes through the non-payment stages", which cannot work without an invoice). A plan with no price for the organization is Cancelled the same way with the reason **plan unavailable**.
- Any increase of a countable feature during the period (a user activated or reactivated, a project or board created or restored) is checked first. If it goes past the current limit, the customer can buy extras within `MaxAdditionalQuantity` for this period (paid before granted); beyond that, they must change plan (flow to be decided).
- **Plan edit warning (decided 2026-12-07):** before saving, the draft is checked against current subscriptions on the plan (`POST /api/admin/plans/{id}/impact`, nothing saved). The confirmation shows how many subscriptions get the change at renewal, which ones won't fit the new limits (with counts), price changes, and **on/off features being switched off** that those organizations have today. The admin confirms or cancels. Needs usage counts (T35).

### Invoice calculation from usage (decided 2026-12-09)

- **Every invoice that bills a plan** (First, Renewal, PlanChange) is calculated from usage at the moment it is issued, for every **quantity** feature of the plan (on/off features are never billed by count).
- For each quantity feature: `included` = the plan's `Quantity`; `extra` = usage above it, rounded **up** to the feature's `AdditionalQuantityStep`; `extra` may not exceed `MaxAdditionalQuantity` (otherwise the plan does not fit and cannot be chosen or renewed).
- Lines: one **Plan** line at the plan price (covers every included quantity), then one **ExtraUnits** line per feature with extras: quantity = extra units, unit amount = the feature's extra price (`BillingPlanPriceFeatureExtra`), with `ApplicationId` and `ApplicationFeatureId` set.
- Example: users included 20, max extra 10, in use 30 → Plan line + "10 extra users × extra price".
- Packs are confirmed: with a step of 5, using 3 over the limit bills 5 (the nearest full pack).
- **The First invoice can include extras the customer chooses** when picking the plan (in whole packs, within `MaxAdditionalQuantity`), added as ExtraUnits lines at the full price (no proration, since the cycle starts then). Without a choice, a new organization's usage is 0, so only the Plan line.
- Extras invoices (mid-cycle purchases) bill only the units bought, prorated from the issue date. The units are granted only when the invoice is paid.
- **Extras invoices are short-lived (decided 2026-12-09, option C):** due on the issue date and **Expired after 1 day unpaid** (a setting). The amount is never recalculated; to buy, the customer starts again and gets a fresh invoice with fresh proration. This stops a customer paying days later for days they could not use.

### Region (decided 2026-12-07)

- Every organization is given a country when it is created. Its region comes from that country; if the country has no region, the default region is used.
- The IP country is used only when there is no organization country yet (the public pricing page before signing up).
- The region is stored on the subscription's price copy (`SubscriptionPlanPrice`), and the subscription records the country (`CountryCode`) the price was taken for.
- An organization may change its country after subscribing. The running subscription is not affected; the next renewal or plan change takes the new country's price (decided 2026-12-09, replacing the 2026-12-08 rule).
- **Countries point to `Country` (decided 2026-12-09):** `OrganizationDetail.CountryCode` and `TenantSubscription.CountryCode` point straight to the world country list. `BillingCountry` is only the mapping country → region: a country is in **at most one** region (unique); a country in no region, or in an inactive region, uses the **default region**.
- **Region rules:** exactly one default region, and it is active; the first region created becomes the default; another region becomes default only by marking it so (the old one is cleared). The currency is locked once any plan is priced in the region. Regions are never deleted, only deactivated; deactivating moves their countries to the default region for new subscriptions and renewals.
- **Region code is made from the name (decided 2026-12-10):** the admin types only a name and a currency. The code is the name in capitals with words joined by hyphens ("Rest of world" → `REST-OF-WORLD`; no Latin letters or digits → `REGION`), at most 16 characters before a suffix; a code already taken gets the lowest free suffix (`GULF-2`). The code is set once and never changes, even when the region is renamed. Region names are unique, ignoring case and outer spaces (database rule); the create and rename forms check `GET regions/name-taken` while typing.
- **Region list (decided 2026-12-10):** listed in the order regions were created (no manual sort order). Each row carries the region's countries (by name) and its gateways in checkout order, so the countries popover filters in the browser with no extra call. Searching a country name or code finds the region it is in ("Qatar" lists Gulf). `PUT regions/{id}/default` makes a region the default in one step; an inactive region is refused.
- **Gateways screen (decided 2026-12-10):** gateways are read-only. `POST gateways/list` is a paged list with search by name or code (Cash first, then by name), gateways only, no regions. `GET gateways/{id}` returns one gateway with the regions it is attached to, for the view-only window. Both need `read_gateways`.

### Renewal and non-payment (decided 2026-12-08 by the owner, changed 2026-12-14; day counts are settings)

- **Grace means unpaid with access; Pending means unpaid without access** (decided 2026-12-14). **Unpaid** (a renewal not paid after grace, no access) and the invoice status **Overdue** are kept in the model for later and are not used now (decided 2026-12-15).
- **Renewal** = the same plan repeating for another billing cycle after a cycle that was already used. Anything else (first plan, plan change, return after cancellation) is not a renewal.
- When a cycle ends, the system issues the **renewal invoice** for the **same subscription** **on the day the cycle ends** (decided 2026-12-15; the T43 row used to say "ahead of the renewal date") and refreshes the subscription's copy to the plan's current version and price. It is **due 7 days after issue**; these 7 days are the **grace period**. During grace the subscription status is **Grace** (active, with the renewal unpaid); paying returns it to Active. Only one renewal invoice exists per cycle (a database rule).
- **Renewal invoice details (decided 2026-12-15):** it is issued at the **Cash** price until online payment exists (an online price could not be paid yet). The extras on it work from the first day of the new cycle, even during grace, because the customer is already using them. Each extra line records the counts it was calculated from (for example "25 users in use, 20 included"). Until real usage counts exist (T35), the count used is "included plus the extras held". The owner is **emailed the renewal invoice with the invoice attached in the same task** (an exception to "notifications come last", like the welcome email), and the email says when the amount differs from the last invoice.
- **Extras that are not used (decided 2026-12-15):** extras the customer holds are charged again at every renewal until the customer reduces them. A "reduce extras" action (applies at the next renewal, never below what the customer uses) is a separate task, planned right after mid-period purchases (T44).
- **Plan edits (decided 2026-12-15):** saving a plan edit offers to **email the organizations on the plan** (their owner, not every user); the toggle starts off.
- **Paid on or before the due date:** the subscription is Active and its period becomes the invoice's cycle (it started when the previous one ended). A payment dated after the due date is not accepted (decided 2026-12-15).
- **Due date passes unpaid (decided 2026-12-15; replaces the 30 days):** the next day's run makes the invoice **Expired** (reason: not paid on time) and the subscription **Cancelled** (reason: not paid): no access, nothing deleted. This covers First, Renewal and PlanChange invoices. Extras waiting on that invoice are cancelled.
- **Paid while Pending** (a first invoice or a restart): the subscription becomes Active and the **cycle starts on the payment date**, running one full interval of the plan from that day.
- **No recording buffer (decided 2026-12-15):** the 3-day buffer built in T42 is removed. An admin must record a payment before the next day's run. A customer whose payment arrived in time but was recorded late is restarted (below). **Late payment** (accepting a payment dated after the due date) is a **future feature**.
- **The last day to pay is the due date (decided 2026-12-15; replaces the 30-day limit of 2026-12-14).** The length of the cycle makes no difference. **The system never issues another invoice** for a cancelled subscription; only an admin can start a new one (restart).
- **Restart (decided 2026-12-15, T46c):** an admin can give an organization with no current subscription (Cancelled for any reason, including stopped by admin) a **new subscription**. They choose the plan (a switched-off plan cannot be chosen) and extras. It is an ordinary First invoice **with no trial** (the trial is already used), **due 7 days after issue**, and the subscription is **Pending** until it is paid. On payment the cycle starts on the payment date and runs one full interval of the plan. Unpaid after 7 days, it is cancelled again by the same rule. If a customer paid on time but was recorded late, the admin restarts them and records the payment on the new invoice the same day.
- **Choosing a new plan while one is running (decided 2026-12-15):** an admin or the customer can do it at any time, using the plan-change flow ("Changing plan", T46b).
- **Price at renewal (decided 2026-12-15):** the plan's current price for the organization's country; a price change reaches existing customers at their next renewal.
- A Pending subscription gives **no access** to the applications; only the billing page is available.
- Data is kept after cancellation; the subscription is Cancelled but nothing is deleted.
- The day counts are settings (global for now).
- **The subscription status is what products act on.** The entitlement endpoint returns it and each product decides what each status allows.
- An admin can set the access state by hand (with a reason recorded), and can cancel an invoice and issue a new one. The old invoice keeps its number and becomes Cancelled.
- A daily job moves subscriptions and invoices through the stages.
- No new renewal invoice is issued while a subscription has an unpaid one, so an absent customer never owes months they did not use.
- **Grace belongs to the billing period, not the invoice.** A period's due date is fixed when its first invoice is issued. A replacement invoice keeps that due date, so reissuing an invoice never restarts the grace period.
- An admin can give more time only through an explicit **Extend due date** action, with a reason, recorded in the history and counted per customer.
- **Extension limits (decided 2026-12-08):** only renewal invoices; at most **one extension per billing period**, of at most **7 days**, only with the extend-due-date permission, and only while **today ≤ due date**. Once the due date has passed, no extension. The invoice keeps `OriginalDueOn`; the limit counts per subscription period, so reissuing an invoice cannot give a second extension.
- **Plan change during grace** is allowed. The renewal invoice stays open beside the PlanChange invoice (see "Changing plan").

### Changing plan (decided 2026-12-08, changed 2026-12-14)

- The customer or an admin can change the plan. Both follow **the same flow as assigning a plan for the first time**, with no separate logic.
- **The old plan keeps running until the new one is paid**, so nobody loses access by asking for a change.
- The request creates a **waiting subscription** on the new plan (status Pending, **not current**, no access) with its PlanChange invoice; the price and features are copied on the day of the request. Only the **current** subscription gives access, and there is only ever one.
- **When it is paid** (admin recording cash, or a successful card payment), in one step: the old subscription is Cancelled (reason: plan changed), and the waiting one becomes current and Active with its **cycle starting on the payment date**.
- **Not paid within 7 days:** the PlanChange invoice is Expired and the waiting subscription Cancelled (reason: not paid). The organization stays on the old plan.
- Only **one waiting subscription** at a time. Choosing again cancels the earlier one and its invoice. The customer or an admin can also cancel the request.
- **A plan change never removes the renewal until the new plan is paid** (decided 2026-12-14). Both invoices can be open and the customer pays only one:
  - paying the **PlanChange** invoice switches to the new plan from the payment date and cancels the renewal invoice;
  - paying the **renewal** invoice renews the old plan and cancels the waiting request;
  - paying neither: the request expires 7 days after it was made, and the old plan is Cancelled at the renewal's due date, like any unpaid renewal.
- **The old cycle ends while a change is waiting:** the renewal invoice is issued as usual, and the PlanChange invoice is reissued **without the credit** (those days are now used) with its **original due date**, so reissuing gives no extra time.
- **Change requested during Grace:** the same rule; the renewal invoice is kept. There is no credit, because the renewal is unpaid.
- **In trial:** the same rule; the trial continues until they pay or it ends.
- **Already Pending** (no access): the change applies straight away, because there is nothing to protect.
- The organization page shows the waiting change (for example "Change to Pro waiting for payment") with a way to cancel it.
- Full price of the new plan; unused days of the old plan are **credited**, calculated on the day the invoice is issued (see below).
- T18c added **`Grace`**, `TrialUsedAt` on the organization and the `TrialDays` 0–365 check.
- Subscription status flow: Trialing → Active (paid) or Cancelled (due date passed unpaid). Pending → Active (first payment) or Cancelled (due date passed unpaid). Active → Grace (renewal issued) → Active (paid by the due date) or Cancelled (due date passed unpaid). Cancelled (plan changed) when a plan change is paid. Unpaid is kept for later and not used now.
- `DueOn` is set on every invoice (renewal: issue + 7 days; First with a trial: the trial end date; PlanChange: issue + 7 days; First without a trial: issue + 7 days (decided 2026-12-15; was the issue date); Extras: the issue date).
- **Fit check:** a plan whose limits are below current usage cannot be chosen (for example 15 active users and a 10-user plan). The customer must reduce usage first. Admins get no override.
- Monthly to yearly (or the reverse) is an ordinary plan change, since the interval belongs to the plan.
- **Zero-price plans:** the invoice is issued for 0 and marked Paid automatically, so the subscription becomes Active at once. A payment of 0 is allowed.
- **Price and region:** a plan change takes the price for the organization's current country. A country change does not affect the running subscription. A renewal keeps the same subscription and takes the plan's current price for the organization's current country.
- **Audit:** every change records who made it (customer or admin) and when. A reason is required when an admin makes it.
- **Credit for unused days (decided 2026-12-09):** only for invoices that were **paid**: the plan invoice and every paid extras invoice of that cycle, each prorated over its own days (extras from the day they were bought). If the credit is smaller than the new invoice, it appears as a negative **Credit** line; otherwise there is no credit line and the whole credit is recorded in **`CustomerBalanceEntry`** (what we owe, from which invoice and plan change). What happens to a balance is decided later. Unpaid invoices give no credit; they are Cancelled. The calculation is built with the invoicing service.
- **Repeated plan changes (decided 2026-12-09):**
  - Credit is calculated from each invoice's **paid total** (after its own credit line), never from the plan price, and only from the paid invoices of the **subscription being replaced**. Invoices of earlier subscriptions are never credited again.
  - When an invoice carrying a **Credit** line is Cancelled or Expires unpaid (for example the customer changes plan again before paying), that credit is moved to `CustomerBalanceEntry` ("credit returned from cancelled invoice"), so it is neither lost nor counted twice.
  - Check: across any chain of changes, total paid − value of days used = total credit given + balance.
- The expired renewal invoice stays as a record and is not collected.

### Trial (decided 2026-12-08)

- Choosing a plan with trial days creates the subscription as **Trialing** and issues its invoice at once. After sign-up and plan selection the frontend sends the customer straight to their dashboard.
- **Paying during the trial ends the trial that day**; the subscription becomes Active and the cycle starts on the payment date.
- **One trial per organization, ever (changed 2026-12-13; was "per organization and per owner email").** `TrialUsedAt` is set on the day the organization gets its **first subscription, with or without a trial** (Unrestricted included), so no later plan ever gives a trial. Paying during the trial ends it that day. The only reset is a plan switched off during the trial.
- During the trial the subscription is **Trialing**. The First invoice is issued at sign-up and **due on the trial end date**. With **no trial** the First invoice is **due 7 days after issue** (decided 2026-12-15; was the issue date) and the subscription is Pending until it is paid.
- **Trial ends unpaid:** the invoice is due on the trial end date; the day after, it is Expired (reason: not paid on time) and the subscription Cancelled. There are no extra days (decided 2026-12-15; replaces the 30 days of 2026-12-14).
- Trial days may exceed the interval (e.g. 60 days on a monthly plan). `TrialDays` is limited to 0–365 by a database check (T18c).
- The invoice price is fixed at issue, so a price change during a long trial does not affect it.
- A first invoice or a restart starts the cycle on the payment date and runs one full interval (paid on the 20th → to the 20th of next month). A renewal keeps its invoice's dates. Late payment is a future feature.

### Invoice status and the subscription

| Invoice | Meaning | Effect on subscription |
|---|---|---|
| Open | Issued, due date not passed | Renewal: Grace. First with trial: Trialing. First: Pending. PlanChange: the waiting subscription is Pending, the old one unchanged |
| Overdue | Not used now (kept for later): an unpaid invoice goes from Open straight to Expired | None |
| Paid | Full amount recorded | Active; paid while Pending starts the cycle on the payment date; extras granted |
| Expired | Not paid by the due date (reason: not paid on time); no longer payable | Subscription Cancelled (not paid); no new invoice from the system. Extras: nothing granted (expires 1 day after issue) |
| Cancelled | Withdrawn by us, with a reason: plan changed, replaced by a new invoice, issued by mistake, or plan switched off | None; plan switched off: subscription Cancelled |
| PartiallyPaid | Not used yet | None |

### Invoice numbering

- Each invoice gets a number when it is issued, from a database-backed counter, safe when two invoices are issued at once. Numbers have no gaps; voided and cancelled invoices keep theirs. Format (decided 2026-12-07): one counter for all invoices, `INV-{year}-{000123}`, restarting at 1 each year (`INV-2027-000001`).

### Invoice structure (decided 2026-12-08, built in T18)

- **No tax.** `TaxAmount`, `TaxLabel` and the `Tax` line type are removed.
- **Statuses:** Open, Overdue, PartiallyPaid, Paid, Expired, Cancelled. Cancelling records when, who and why.
- **Kinds:** First (new subscription), Renewal, Extras (mid-period purchase), PlanChange, Manual.
- **Numbering:** unique `Number`; a yearly counter table (year, last number) issues `INV-{year}-{000001}` safely under concurrency.
- **Header** keeps totals and snapshots only; the seat columns are removed (seats are lines).
- **Lines:** `ApplicationId`, `ApplicationFeatureId`, `PeriodStart`, `PeriodEnd`, `SortOrder` added.
- **Replacement chain:** `ReplacesInvoiceId`; a replacement bills the same period and copies the due date (required), so reissuing never restarts grace. Only one Open invoice per chain. Due-date extensions go to a history table (old date, new date, reason, who, when).
- **On the invoice:** our company's name and address (from configuration) and the payer's name and address **copied from the organization at issue time**, so later changes to the organization never alter an issued invoice.
- **Cash payment:** reference number (optional, unique when given), notes, attachment, recorded by; no payment method (decided 2026-12-14). At most one Succeeded payment per invoice; amount and currency equal the invoice's.
- **Payment attachment (pattern built 2026-12-14):** a `AppFiles` row per file (with its `OrganizationId`), written and read only through `FileService`, stored at `{organizationId}/Payments/{paymentId}/{fileId}_{name}` on local disk (default `wwwroot/UploadedFiles`, never served publicly) or in a private S3 bucket (`FileStorage:Type`). Each row remembers its storage. PDF, JPG or PNG up to 5 MB. The payment keeps `AttachmentFileId`.
- **Currencies (decided 2026-12-10):** `Currency` is the ISO 4217 list Suite360 uses, stored by ISO number (USD 840, AED 784, PKR 586; `NA` = 0, not specified). `CurrencyCatalog` gives each one its name, symbol, flag (flagcdn.com country code) and ISO decimal places. Not specified, metals, funds and bond units, test codes and replaced currencies (HRK, SLL, ZWL, ANG, BGN, CUC, VED) stay in the list but can't be chosen for a region. ZWG added; XCG left out because ISO gives it ANG's number. The admin picks a currency from a searchable list with flags.
- **Currency decimal places (decided 2026-12-09, extended 2026-12-10):** ISO decimal places for every currency (JPY 0, EUR 2, KWD 3), except PKR 0 (whole rupees). Every amount is rounded **half away from zero** (600.5 → 601), once per line; the invoice total is the sum of the rounded lines.

### Statuses and invoice lines

- **Subscription status:** Trialing 0, Pending 1, Active 2, Grace 3, Unpaid 4, Cancelled 5 (renumbered by T43b, decided 2026-12-15; `Renewed` is removed). **Unpaid** is kept for later and not used now. Cancelled has a reason: **not paid**, **plan changed**, **stopped by admin**, **plan does not fit** or **plan unavailable** (for example the plan was switched off); the reason and time are recorded. Trialing, Pending, Active, Grace and Unpaid can be current. (Decided 2026-12-14; PastDue, Superseded and Suspended are removed. Built by T41b.)
- **Invoice status:** Open, Overdue, PartiallyPaid, Paid, Expired, Cancelled. **Overdue** is kept for later and not used now (decided 2026-12-15). (Voided is merged into Cancelled, decided 2026-12-14; built by T41b.) Both invoices and subscriptions use the spelling "Cancelled".
- **Invoice line:** `LineType` (Plan, ExtraSeats, ExtraFeature, UpgradeCharge, UpgradeCredit, Manual), `ApplicationId?`, `ApplicationFeatureId?`, Description (copied at issue), Quantity, UnitAmount, LineTotal, PeriodStart, PeriodEnd, `TenantFeatureAdjustmentId?`, SortOrder.

### Technical

- Optimistic concurrency uses PostgreSQL `xmin`, replacing the `byte[] RowVersion` columns.
- The JWT issuer and audience are validated.
- `X-Debug-TenantId` is removed.
- The access token may also arrive in the `?access_token=` query string or the `X-Authorization` header. Both are needed and stay.
- Integration tests run against real PostgreSQL through Testcontainers. Docker is available.

### Parked

- **Plan history, built at the end (recorded 2026-12-10).** Record every plan change (who, when, what changed), like the feature history.
- **Feature history window, improve at the end (recorded 2026-12-10).** The History window on the application page is a plain list for now; redesign it once billing is complete.
- Shared users across applications (decided 2026-12-07: separate per application for now).
- Partial payments.
- Plan-change notifications by email.
- All notifications (invoice issued, reminders, overdue, subscription canceled, plan changes) are built **after billing is complete** (decided 2026-12-07). **Exception (decided 2026-12-13):** the welcome email to a new organization's owner, with its first invoice as a PDF, is built with T30.
- Customer-chosen "cancel at end of period".
- Products keep a short-lived cache of entitlements (decided 2026-12-07).
- **Open problem, solve at the end (recorded 2026-12-09): removing a country from a region can quietly end subscriptions.** The organization falls back to the default region; if its plan has no active price there, the next renewal finds no price and, by the non-renewal rule, the subscription is Cancelled at the end of its cycle. A solution is still to be found.
- **Country removal warning, wired at the end (decided 2026-12-09).** `RegionService.GetCountryRemovalImpact` and its repository method are built but not exposed: organizations in the country, their current subscriptions, renewals in the next 14 days, the fallback (default) region and its currency, and how many subscriptions would not renew because their plan has no price in the fallback region. Once everything else is developed, an endpoint calls it and the screen shows it in a dialog before removing. Warn only: the admin may still remove the country.

### Feature usage (built at the end; discuss the design with the owner first, based on the state of billing at that time)

Decided 2026-12-07:
- Limits are per application: Suites projects and TimeLinks projects are separate `BillingPlanFeature` rows with their own quantities.
- **Over the limit:** only new creation is blocked; existing data is never deleted or hidden. Nothing is charged mid-period automatically. Instead, creating an item over the limit shows a prompt to buy extras; the extras invoice includes the items already over the limit.
- **When billing is down:** products check against their last cached limits and keep their own usage counts in a structure like billing's; they sync to billing when it is back. Overage found on sync is handled like any other overage.

Ask the owner before building:
- Two requests adding the last free slot at the same moment (check-and-reserve or not).
- What counts as "in use" per feature (archived, in trash, invited-not-accepted).
- Limits during a trial.
- Which product reports a feature shared by several products.
- Usage history (daily snapshots) — wanted later, not now.

Proposed design:

- Billing keeps a **current count per organization per countable feature** (one row each, a running total, not an event log).
- Products report the new count when they create, archive or delete a countable item; billing asks for a full recount once a day to correct drift.
- Users are counted by billing itself (active users only).
- Before adding an item, a product asks billing whether it fits; the answer is yes, or no with the reason and the options (buy extras up to N, or change plan).
- Each renewal invoice stores the counts it was calculated from.
- Not usage-based pricing: nothing is charged per action.

### Safeguards (decided 2026-12-07)

- A cash payment's **reference number is optional** (decided 2026-12-14); one that is already on another payment is refused.
- Separate admin permissions for recording payments, changing a subscription's access state, cancelling or voiding invoices, and extending due dates.
- **One trial per organization**, set by its first subscription (changed 2026-12-13).

### Disabling a feature (decided 2026-12-07)

- An admin can disable and re-enable an `ApplicationFeature` for every organization at once: `IsDisabled`, `DisabledReason` (enum), `DisabledMessage`, optional `DisabledUntil`, and who/when.
- `DisabledReason`: `Maintenance` (planned work), `Incident` (broken or outage), `Security` (vulnerability being fixed), `Deprecated` (being retired), `Other` (message required).
- Product entitlement cache: about 5 minutes; final value decided in T38.
- It does **not** change plans, subscription copies or invoices. The entitlement endpoint returns the feature as entitled but unavailable, with the message, and products hide or disable it.
- No automatic credit; an admin may add a manual credit for a long outage.
- **Decided 2026-12-10:** mandatory features (such as Users) can never be disabled. A feature of an inactive application can't be disabled. The optional end time must be in the future; once it passes the feature counts as enabled straight away, and a background job (every minute, `FeatureSchedule` settings) then enables it in the database and logs it. **Decided 2026-12-10:** a Deprecated feature has no end time; it stays disabled until an admin enables it. Disabling an already disabled feature replaces its reason and message.
- **History:** every disable and enable is logged in `ApplicationFeatureHistory` (reason, message, end time, who, when); never edited or deleted. An automatic enable is logged as `EnabledAutomatically`, at the end time, with no person (shown as "By the system").
- **Seeder (decided 2026-12-10):** adds applications and features from code and keeps their names, descriptions, kind, unit, mandatory flag and order in step (and an application's active flag). It never deletes one and never changes whether a feature is disabled. Features have no active flag: `IsDisabled` is their only on/off state (`ApplicationFeature.IsActive` removed 2026-12-10). Retiring a feature for new plans only is not possible yet; add it when needed.
- **Permissions:** `read_applications` and `disable_application_features` (disable/enable), in the Applications group.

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
| T10 ✅ 2026-12-07 | Interval moves to `BillingPlan`, `Quarterly` removed, active-price uniqueness becomes (version, region). Done: `BillingInterval` is `Monthly = 0`, `Yearly = 1`; migration `MovePlanIntervalToPlan`. |
| T11 ✅ 2026-12-07 | Remove `BillingFeature`; adjustments, overrides and extras point at `ApplicationFeature` or `BillingPlanFeature`. Done: extra prices → `BillingPlanFeatureId`; purchased extras (`TenantFeatureAdjustment`) and free overrides (`TenantFeatureOverride`) → `ApplicationFeatureId`; `FeatureKind` (Boolean, Quota) replaces `BillingFeatureKind`, `Metered` removed (no usage-based pricing); migration `RemoveBillingFeature`. |
| T12 ✅ 2026-12-07 | `BillingPlanApplication`; features move under the plan application. Done: `BillingPlanApplication` (version, application, sort order; an application once per version); `BillingPlanFeature` and `BillingPlanPresentation` hang under it. **No `BillingPlanLine`**: pricing-card content uses `BillingPlanPresentation` (decided 2026-12-07). `BillingPlanFeature.ExtraUnitAmount` removed; extra prices live only per region. A plan feature must belong to its plan application's application, **enforced by the database**: `BillingPlanFeature.ApplicationId` with composite foreign keys to `BillingPlanApplication (Id, ApplicationId)` and `ApplicationFeature (Id, ApplicationId)`. Migration `AddPlanApplications`. |
| T13 ✅ 2026-12-07 | Seats become the `users` feature (`Quantity`, `MaxAdditionalQuantity`, `SeatBillingModel`); version seat columns removed. Done: `BillingPlanFeature` gains `MaxAdditionalQuantity` and `AdditionalQuantityStep` (extras bought in multiples of the step) for every feature; `IsAdjustable` removed (adjustable = `MaxAdditionalQuantity > 0`); `SeatBillingModel` is set only on the users feature and only picks the screen labels ("Minimum users" for per seat, "Included users" for bundle) — both bill from `Quantity`. Version seat columns and `BillingPlanPrice.ExtraSeatAmount` removed; extra seat prices are per-region extras like any feature. `ApplicationFeature.IsMandatory`: a plan cannot be saved unless every plan application includes all its application's mandatory features (checked when saving a plan, T27). The feature catalog is defined in code and seeded like applications (`ApplicationFeatures.FeatureSet()`: new rows added, every property kept in sync, rows removed from code deleted). A mandatory `users` feature is seeded for Suites, TimeLinks and Mattermost; the plan editor (T27) requires it per plan application and shows it as Minimum/Included users, Additional users, Additional users step. Database checks: quantity ≥ 0, step ≥ 1, max extra ≥ 0 and a multiple of the step. Invoice seat snapshot columns are reworked in T18. Migration `UsersAsPlanFeature`. |
| T14 ✅ 2026-12-07 | `xmin` concurrency replaces `RowVersion`. Done: the empty `byte[] RowVersion` columns (never filled by PostgreSQL, so the check never fired) are removed from invoices, subscriptions, subscription changes, feature adjustments, plan versions and presentations; each now has `uint Version` mapped to PostgreSQL's `xmin` (`IsRowVersion()`). A stale save throws a concurrency error. `User` and `Role` not covered yet (later). Migration `UseXminConcurrency`. |
| T15 ✅ 2026-12-08 | Restricted deletes and the `SaveChanges` guard for money records. Done: marker interface `IFinancialRecord` on invoices, invoice lines, invoice payments (`BillingPayment` renamed `BillingInvoicePayment`), webhook events, subscriptions, subscription changes and feature adjustments; `SaveChanges` refuses to delete any of them (nothing is saved); the cascades invoice → lines, invoice → payments and subscription → adjustments are now `Restrict`; a test fails if any money record gains a cascade. Migration `RestrictFinancialRecordDeletes`. |
| T16 ✅ 2026-12-08 | `OrganizationApplication` replaces the per-application organization columns. Done: one row per organization per product (`ExternalOrganizationId` as text, up to 100 characters, so any id format fits; `ProvisionedAt`); unique (organization, application) and (application, external id); the three old columns removed. `IsActive` with `DeactivatedAt`, `DeactivatedBy`, `DeactivationReason`: an admin can block one organization from one product. **The link can only take access away, never grant it**: an organization may use an application only if the application is active, the subscription includes it and is not Canceled, the link is active, and the feature is not disabled (checked by the entitlement endpoint, T38). Not tenant-filtered, because products look it up by their own id. Who creates the link (billing calls the product, or the product reports its id) is decided in T31. Migration `AddOrganizationApplications`. |
| T17 ✅ 2026-12-08 | `UserApplicationAccount`. Done: an organization user's account in each product (`ExternalUserId` as text, up to 100 characters, not empty; `CreatedAt`; `IsActive`, `DeactivatedAt`, nullable `DeactivatedBy`). Unique (user, application) and (application, external id). Active accounts are that application's seats (users are separate per application). Inactive accounts are kept, never deleted. System admins never get accounts — enforced by the service, not the database. Products report accounts in T32. Migration `AddUserApplicationAccounts`. |
| T18a ✅ 2026-12-08 | Done as below, plus `CompanyProfile` (our company as seller: name, legal name, registration number, email, phone, website, address; one row edited by admins, not configuration). Plan version and price are set together. Every kind must link to its plan, except **Manual**, which may link to a plan (a charge related to it) or have none (e.g. a setup fee) — enforced by the database. Database checks: total ≥ 0, period end ≥ start, due date present exactly on Renewal invoices, an invoice replaced at most once, line total = quantity × unit amount, quantity > 0. Migration `InvoiceStructure`. Scope: `Address` table (line 1, line 2, city, state, postal code, country) linked from `OrganizationDetail`; invoice header (statuses, kinds, no tax, seat columns removed, unique number, due date on renewals only, replacement chain, voided/cancelled trail, seller and payer copied as text at issue); invoice lines (application, feature, period, sort order, description; `LineTotal = Quantity × UnitAmount`); periods and due dates as `DateOnly` |
| T18b ✅ 2026-12-09 | `InvoiceNumberCounter` (year, last number); `InvoiceDueDateExtension` history (one per subscription period, 1–7 days later than the old date, `OriginalDueOn` on the invoice); `DueOn` required on every invoice; payment fields (notes, attachment path, recorded by; cash = the Cash gateway, no method column; `ExternalPaymentId` unique per gateway; one Succeeded payment per invoice; amount ≥ 0; `Refunded` removed); permissions `record_payments` and `extend_invoice_due_date` in the Invoices group |
| T18c ✅ 2026-12-09 | Subscription cleanup: `BilledSeats` and `CancelAtPeriodEnd` removed; `Grace` status; Canceled/Superseded can never be current; period as dates (`DateOnly`); `TenantSubscriptionChange` becomes the plan-change audit (from/to, invoice, `CreditAmount`, `ChangedByAdmin`, `ChangedBy`, `Reason` required for admins; proration, type and status columns removed); `Credit` invoice line type (the only negative line); `CustomerBalanceEntry` (recorded only); `TrialUsedAt` on the organization; `TrialDays` 0–365 |
| T18d ✅ 2026-12-09 | **One person in many organizations** (decided 2026-12-09; products allow it). Database only: `UserApplicationAccount` gains `OrganizationId` (one row per person, organization and application, keeping its own `IsActive`/deactivated columns). Unique on (user, organization, application) and on (organization, application, external user id), so the same external id may appear in different organizations of one application; the same person has different ids in different applications. Seats = active accounts per organization and application. Organization users no longer use `User.TenantId` (system admins unchanged); each existing account takes the organization of its user's current `TenantId`. No `OrganizationMember` table and no customer sign-in or organization switching: this repo builds the admin portal only. `OrganizationMember` (role per organization) is added only if a customer portal is built later |
| T19 ✅ 2026-12-09 | Subscription snapshot tables: `SubscriptionPlanPrice`, `SubscriptionPlanPriceFeatureExtra`, `SubscriptionPlanApplication`, `SubscriptionPlanFeature` (composite keys with subscription and tenant); `Renewed` subscription status |

### Pure logic (unit tests only)

| # | Task |
|---|---|
| T20 ✅ 2026-12-09 | `BillingPeriod`: next period start (monthly = start + days of the start month, February as 30; yearly = 365 or 366), days in period, days left; UTC |
| T21 ✅ 2026-12-09 | `BillingPricing`: extra units in whole packs and the fit check, line amounts, proration, plan-change credit, rounding per currency. `IsUnlimited` on `BillingPlanFeature` and `SubscriptionPlanFeature` |
| T22 ✅ 2026-12-09 | Plan comparison (`PlanComparison`, pure code): subscription copy or plan (published or draft) vs plan → list of differences, each Better / Worse / Neutral for the customer. Reports price, currency (country change; price then neutral), interval (neutral), applications added/removed, features on/off, quantity, unlimited ↔ limited, max extra, pack size (neutral), extra price. Not compared: seat model, names, sort order. Fit with usage is T35/T46a |

### Catalog APIs (system portal)

| # | Task |
|---|---|
| T23a ✅ 2026-12-09 | Regions backend: `BillingCountry` becomes country → region mapping (unique country); `OrganizationDetail` and `TenantSubscription` get `CountryCode` → `Country`; one active default region (database rules); `read_regions` / `create_regions` / `update_regions`; endpoints `api/admin/regions` (lookup, list, details, create, update; countries added one at a time with `POST regions/{id}/countries`, removed with `DELETE regions/{id}/countries/{code}`, and moved from any region in one step with `PUT regions/{id}/countries/{code}` (no gap in the default region); a country already in another region is refused, naming that region, and a unique index backs this) and `countries/lookup`; `RegionService.ResolveForCountry` (active region, else default) |
| T23b ✅ 2026-12-10 | Regions and gateways screens: designed on the canvas for approval (regions list with countries popover and gateway capsules, create region with name and currency only, countries, gateways, disable warning, set default; read-only gateways list and details). Backend: region code generated from the name; unique region names with `GET regions/name-taken`; region sort order removed (listed by creation date); list rows carry countries and gateways; search by country; `PUT regions/{id}/default`; `read_gateways` with `POST gateways/list` and `GET gateways/{id}` |
| T23c ✅ 2026-12-10 | Regions and gateways screens in Vue (built 2026-12-10): regions list, create and edit region (name and currency; the currency locks once plans are priced in the region, and the code never changes), countries with flags, gateways, set default; read-only gateways list and details; searchable currency picker with flags |
| T24 ✅ 2026-12-09 | Gateways and region gateways: `GET api/admin/gateways` (read-only); one gateway at a time: attach `POST regions/{id}/gateways` (switched-off or already attached refused), detach `DELETE regions/{id}/gateways/{gatewayId}` (Cash and gateways used by plan prices refused), enable or disable `PUT regions/{id}/gateways/{gatewayId}` (Cash cannot be disabled), checkout order `PUT regions/{id}/gateways/order` (every attached gateway once); `GET api/admin/regions/{id}/gateways/{gatewayId}/impact` (disable warning); region details and list show gateways and online-gateway warnings; Cash attached to every region; Stripe not a merchant of record |
| T25a ✅ 2026-12-10 | Applications backend: paged list with search and feature counts, details with features, feature history; disable (reason, message, optional end time) and enable; seeder never deletes and never changes the disabled state; `ApplicationFeatureHistory`; two permissions |
| T25b ✅ 2026-12-10 | Applications screens designed on the canvas for approval: applications list, application details with features, disable window, enable confirmation, history |
| T25c ✅ 2026-12-10 | Applications screens: paged list (features, disabled now, status) and an application page with its features. Disable or change the reason (reason, message, optional automatic end time in the admin's time zone), enable with a confirmation, and history per feature. Mandatory features have no Disable; admins without `disable_application_features` see the page read-only. Background job enables features at their end time and logs it as automatic; Deprecated has no end time |
| T26a ✅ 2026-12-10 | Plan classes (built 2026-12-10): a price per region **and gateway** (`BillingPlanPrice.BillingGatewayId`, one active per version, region and gateway; `BillingPlanPriceGateway` removed), extras listed on each price, the gateway copied into `SubscriptionPlanPrice` and recorded on the invoice, subscription status **Suspended** with `SuspendedAt` and `StatusReason`, `RenewalStoppedAt` and its reason, `xmin` on `BillingPlan`; migration `PlanPricesPerGateway` |
| T26b ✅ 2026-12-11 | Plans backend, draft basics (built 2026-12-11): `POST plans/list` (search on name and code; filters status, active, public, interval; sort by created or name), `GET plans/{id}` (basics, trial days, version status, application and price counts, `hasSubscriptions`, current-subscription count, `version` for the concurrency check), `POST plans` and `PUT plans/{id}` (name, description, interval, trial days, public, optional code stored in capitals; no code means make one from the name, and a taken code gets a -2 suffix; the interval and the code are refused once the plan has any subscription; a save from an out-of-date `version` is refused), `GET plans/name-taken`, `GET plans/code-taken`. Plan names unique ignoring case; name up to 100, description up to 1,000, code up to 40 characters; migration `PlanNamesAndCodes` |
| T26c ✅ 2026-12-11 | Whole-plan save (built 2026-12-11): `POST plans` and `PUT plans/{id}` take the whole plan (basics, `rowVersion`, `currentVersion` with applications, features and prices); `GET plans/{id}` returns it with names; list items carry a `currentVersion` summary; a draft's prices are saved after its features in one transaction, so a price error saves nothing; a removed draft feature takes its extra prices with it (migration `PlanFeatureExtrasDeleteWithFeature`) |
| T26d ✅ 2026-12-12 | Plan screens: list and stepper (basics, billing model, applications and features, prices) with publish, schedule and switch off/on; Save changes saves the complete plan (drafts and published), the last step publishes; designed on the canvas, then built in Vue |
| T26e ✅ 2026-12-13 | Plan view page (built 2026-12-12): read-only plan page with its actions; prices as a table per region with change, add and switch off/on in pop-ups; `POST plans/{id}/organizations/list` (paged, search by organization name, `read_plans`); the stepper moves to `/plans/:id/edit`; switching a price in the stepper needs `update_plans` like the endpoint | Done |
| T27 ✅ 2026-12-11 | Plan applications and features, step 3 (built 2026-12-11): `GET plans/catalog` (active applications with their features, for plan editors), `GET plans/{id}/applications`, `PUT plans/{id}/applications` (replaces the whole step in the order sent; only active applications and their own features; mandatory features required and included; on/off features take no numbers; a quota feature is unlimited or has a quantity, users at least 1; extras in whole packs; extra prices of removed features, or features that no longer sell extras, are removed). Locked once published. The seat model moved to the plan version (`SeatBillingModel` on `PUT plans/{id}`, locked once published); migration `SeatModelOnPlanVersion` |
| T28 ✅ 2026-12-11 | Plan prices (step 4): read the prices with the regions, gateways and extra-selling features to choose from; replace a draft's prices; on a published plan add a price, change an amount (old row kept and linked), switch a price off (warning when it is the default region's last active price) or on. Active regions and enabled attached gateways only; amounts 0 or more in the currency's decimals; one extra price per extra-selling feature |
| T28b ✅ 2026-12-11 | Publish: `publish_plans` permission; check endpoint listing every problem (with its step) and warnings; publish now or schedule up to 1 year ahead (change or cancel); background job publishes scheduled plans after checking again, emails the admin and clears the schedule when it fails; version Published and plan active |
| T28c ✅ 2026-12-11 | Switch a plan off and on (`publish_plans`): impact counts for the confirmation; switch off with a required reason, in one transaction: trials Cancelled/Canceled with the trial record reset, unpaid plan invoices Voided and subscriptions Suspended, unpaid Extras invoices Voided, paid subscriptions marked will not renew, pending payments Failed; switch on after the publish check, changing nothing already done |
| T29 ✅ 2026-12-13 | Unrestricted internal plan (built 2026-12-13): `BillingPlan.IsUnrestricted` (at most one, unique filtered index; migration `UnrestrictedPlan`); `UnrestrictedPlanSeeder` creates it at startup and keeps it complete (every application and feature, quota features unlimited, a 0 Cash price in every region; it only adds, never removes); a region saved through the API gets or updates the plan's Cash price in the same transaction; every plan write endpoint refuses it with one message; its prices are ignored by the region currency lock and the region and gateway price counts; the plans list and plan page show it as Internal with no actions, and its edit page sends you back to the plan page |

### Organizations

| # | Task |
|---|---|
| T30 ✅ 2026-12-13 | Create an organization with its plan, in one transaction: organization, detail, settings, owner user; the subscription with its copy of the plan (from T33); the first invoice with its number, seller and payer copied (from T39 and T40), 0 marked paid; `TrialUsedAt`; the welcome email with the invoice PDF (QuestPDF); `read_organizations` and `create_organizations`; Unrestricted only for Owners. See "Creating an organization". Adds to `OrganizationDetail` three enum columns from the create form: `CompanySize` (1-10, 11-50, 51-200, 201-500, 501-1000, 1000+), `Industry` (Software & IT, Marketing & Advertising, E-commerce & Retail, Finance & Insurance, Healthcare, Education, Consulting & Services, Media & Entertainment, Non-profit, Other) and optional `ReferralSource` (Google search, Social media, LinkedIn, YouTube, Friend or colleague, Blog or article, Event, Other). The owner (`OwnerUserId`) is also the billing-email contact: no separate billing contact; the invoice payer email comes from the owner (fallback: the organization email). **Built:** `POST api/admin/organizations` and `GET api/admin/organizations/plan-options?countryCode=` (both `create_organizations`); the owner is a new organization user (`ServicePortal`, `AuthStatus.None`, no role) or the existing one with that email; first invoice period starts on the trial end (or today), due then, payable for one interval; a 0 total is Paid and Active at once; extras are `TenantFeatureAdjustment` rows (PendingPayment until paid) with ExtraUnits lines; invoice numbers from the yearly counter inside the save transaction; the email outbox stores the invoice id and the PDF is built when the email is sent. Seller details come from `CompanyProfile`, which has no seed or screen yet (empty until filled in). Migration `OrganizationCreate` |
| T30b ✅ 2026-12-14 | Organization screens and Company profile, as approved on the canvas (Customers and Settings pages). **Organizations list** (`read_organizations`): name and slug, owner, country and region, plan (Internal label), subscription status, next date, created; search by name, slug or owner email; filters for status, plan and region; Create organization (`create_organizations`). **Create organization**: a 6-step form like the plan stepper (Organization, About, Owner, Plan, Extras, Review); Next checks the step, Back and jumping are free, nothing is saved until Create. Company size, industry and referral source are pills (a new shared pill-group control), no dropdowns. The owner email is checked while typing: free, an existing organization user (this organization is added to them), or an admin (refused on the field). The plan step is a full-width list of the plans on offer with search and filters (billing Monthly/Yearly, users Bundle/Per seat, trial); choosing a plan opens the Extras step. The review is one summary sheet with labelled facts and Edit buttons: organization, about, owner, plan (billing, price, users billed, trial, starts), extras bought, and the first invoice lines, total and dates. No side panel. **Organization page** (`read_organizations`): header with initials, status and chips; tiles for plan, trial left, next invoice and applications; tabs Overview, Subscription (its copy of the plan, extras waiting for payment), Invoices, Users, Applications. Invoices are view only: an info button with a "View invoice" tooltip opens a modal laid out like the PDF. No actions yet (edit, change plan, record payment come later). **Company profile** under a new Settings section: name and billing email required; legal name, registration number, phone, website and address optional; changes apply to invoices issued afterwards; read-only without the update permission. New permissions `read_company_profile` and `update_company_profile` (Owners get them). No bank details for now. **Backend**: `POST api/admin/organizations/list` (paged list), `GET api/admin/organizations/{id}` (detail with subscription, features, users, applications), `GET api/admin/organizations/{id}/invoices` and `GET api/admin/organizations/{id}/invoices/{invoiceId}` (invoice as issued), all `read_organizations`; `GET api/admin/organizations/owner-email?email=` (`create_organizations`); `GET` and `PUT api/admin/company-profile` with `rowVersion`. Plan options gain the fields the filters need (users billed, applications). Tests for the new endpoints, the permission checks, the owner-email answers, the company profile save, and the front-end screens. **Built:** besides the screens above, the region lookup is also open to `read_organizations` (for the list filter) and the country lookup to `create_organizations` (for the country step); the plan filter on the list shows only to admins with `read_plans`; `CompanyProfile` gained a row version (migration `CompanyProfileVersion`); the shared `FormSection` was copied to `components/page` because the plans copy stays for `PlanDetailView`. **Plan step paged (2026-12-14):** `GET plan-options` is replaced by `POST api/admin/organizations/plan-options/list?countryCode=` (10 a page; filters `interval`, `seatBillingModel`, `hasTrial`; search matches plan and application names; region returned with each page). It loads only the plan's active Cash price in the country's region, not every price. The plan step fetches again on every filter change, search (after a 0.3 s pause) and page change; the chosen plan is kept for the Extras and Review steps. |
| T30c | **Built 2026-12-14 (design and scope approved the same day); the full integration suite was not run on the finished code (skipped at the owner’s request); the organization read tests passed.** Added after review: the application cards on the Subscription tab collapse, and the invoice and payment filters sit on one line. Built as below, except the "Earlier subscriptions" table: no subscription can end or be replaced yet, so there is no history to list; it moves to T46. Organization page redesign (`read_organizations`). **Header:** initials logo, name, chips (slug, country and currency, owner, created); Edit, Record payment, Change plan and a ⋯ menu are drawn but disabled ("comes with a later update"), and no organization action routes are added yet. **Status card under the name, collapsible:** title and days left ("14-day trial period, 12 days remaining"), a one-line explanation, a progress bar (start, today, end), and a side column with the next invoice (amount, due date, number) and the applications; collapsed it shows one line. Variants for trialing, active, pending (overdue), ended and no plan. **Tabs:** Overview (unchanged); Subscription (unchanged from today; only organizations with no plan or an ended subscription also get an "Earlier subscriptions" table, and a warning banner sits above the status card); **Invoices** as a table, not cards: number, status, kind, issued, due, payable until, amount, and the info button; filters for search (invoice number), status (multi), kind (multi), issued range, due range and amount range; paged; **Payments** as a ledger table (date, what happened, invoiced, paid, balance owed) with search, an All / Invoices / Payments switch and a date range, with the totals (invoiced, paid, balance owed) as one plain line under the table; **Users** with a switch (All and each application), the owner under All and an empty state per application until T31, T32; **Applications** as cards (in the plan, link status, users, each limit as "Not reported yet" until T38); **More** with Activity log and Notes as empty states. **Invoice view** is the same document as the backend PDF (seller, INVOICE with a status stamp, Bill to, invoice details, plan, applications, region and trial, lines with their period, total, how to pay or Paid, footer), opened from the info button, view only, with a **Download PDF** button. Issued invoices are already frozen: seller, payer, plan and lines are copied onto the invoice when it is issued and the PDF is built from that copy; nothing here changes that. **Backend:** `POST api/admin/organizations/{id}/invoices/list` (paged; filters status, kind, issued range, due range, amount range; search by number) replaces `GET .../invoices`; the invoice detail gains plan, applications, region, trial dates, payable until, paid date and the seller and payer exactly as copied; `GET api/admin/organizations/{id}/invoices/{invoiceId}/pdf` returns the PDF from the existing renderer; `POST api/admin/organizations/{id}/ledger/list` (paged; type, search, date range; returns the totals) lists invoices only until T41 adds payments, with balance owed = the unpaid amount of open, overdue and partly paid invoices (voided, expired and cancelled invoices are not owed); all `read_organizations`. **Not in this task:** Edit, change plan and record payment (T41, T46), users per application (T31, T32), use against limits (T38), Notes and Activity log. **Done alongside this task:** the Organizations list has a ⋯ menu with View organization; Company profile uses the new `CountrySelect`. **Impact:** no business rule changes; the invoices list endpoint is replaced; the organization page and invoice modal tests are updated. **Tests:** invoice list filters and paging, the invoice detail fields, the PDF endpoint and its permission, the ledger totals, and the page screens (status card collapse, filters, the invoice view and Download PDF). |
| T30d | **Feature parents (approved 2026-12-14).** A feature can have a parent (one level, same application). A plan can include a child only with its parent, on save and on publish; in the plan form the child is indented and can be ticked only once its parent is, and unticking the parent unticks it (like permissions). A quota parent counts as selected whatever its number. Suites: **Projects** is the parent of **Boards** and of the new on/off feature **Client Management** (separate from the TimeLinks one). Disabling a parent for everyone switches its children off too (shown as "Off because Projects is off"; enforcing it for organizations comes with T35). Published plans and existing subscriptions are left as they are. The Integrations description no longer names ZKTeco. **Built 2026-12-14** (designs approved the same day): migration `FeatureParents`, seeder, save and publish checks, the indented plan form step and Applications page; every feature keeps its History button. New tests are written but were not run (skipped at the owner’s request). |
| T31 | Organization applications (link to each product's organization) |
| T32 | Organization users and their application accounts |

### Subscriptions, entitlements and enforcement

| # | Task |
|---|---|
| T33 | Create a subscription with its snapshot |
| T34 | **Built 2026-12-15 with T43.** Renewal creates the next subscription with a fresh snapshot, or cancels it when the plan can no longer be renewed (plan does not fit, or no price). **Built together with T43** (decided 2026-12-15). **Reworked by T43b:** it renews the same subscription |
| T35 | Entitlement service (limits from the snapshot plus active extras); feature usage counts per organization |
| T36 | Limit check before any increase: creating or reactivating a user, and products asking before adding a countable item; offers extras within the limit |
| T37 | Service-to-service authentication for applications |
| T38 | Entitlement endpoint for applications (each product enforces module features against it) |

### Invoicing and payments

| # | Task |
|---|---|
| T39 | Invoice numbering |
| T40 | First invoice on subscription create (cash path) |
| T41 | **Built 2026-12-14.** Record a cash or bank transfer payment (full amount only, `record_payments`), with the invoice list and invoice screens (`read_invoices`). **Moved up (2026-12-13)**. Fields: payment date (not in the future, not before the invoice was issued, not after its payable-until day), reference number (optional, unique), notes and a receipt file (both optional, admins only; PDF, JPG or PNG up to 5 MB). **Effects:** invoice Paid; subscription Active; the first period starts on the payment date on the invoice, its lines and the subscription; paying during the trial ends it that day; the invoice's extras become usable; the owner gets a **Payment received** email with the paid invoice attached (moved here from T47). Recording can't be undone and the receipt can't be replaced or removed. **Only First invoices** can be paid for now: renewal and plan-change invoices are added with the tasks that issue them (T43, T46). **Screens:** Invoices (all organizations; search by number or organization; status, kind, issued and due filters), the invoice with its payment, and the Record payment dialog, also opened from the organization page. |
| T41b | **Built 2026-12-15.** Status cleanup (decided 2026-12-14): remove PastDue, Superseded and Suspended; Cancelled with a reason (not paid, plan changed, stopped by admin); merge the invoice status Voided into Cancelled; spell it "Cancelled" everywhere; convert stored data; update plan switch off, the screens, filters and tests |
| T42 | **Built 2026-12-15** (runs hourly). Lifecycle job: on a passed due date the invoice is Overdue and the subscription Pending; when the payable time ends, invoice Expired and subscription Cancelled (not paid); safe to run twice. Includes the 30-day payable limit for First and Renewal invoices, which also changes the latest payment date in Record payment (built in T41 as one interval) **Changed by T43b (2026-12-15):** the last day to pay is the due date; the 30-day limit and the 3-day buffer are removed. |
| T43 | **Built 2026-12-15.** The job also renews (hourly). Until usage is counted (T35) a plan never fails to fit, so "plan does not fit" is built and unit-tested but cannot happen yet; renewal extras are the held ones. Renewal invoice, issued **on the day the cycle ends** with the rules in "Renewal and non-payment": Cash price, extras held and lowered to the plan's maximum or raised by usage, recorded counts, Grace, the invoice emailed to the owner, recording a payment on a renewal (paid by the due date keeps the dates; paid later starts the cycle on the payment date), and the two new cancellation reasons **Reworked by T43b:** a renewal no longer creates a new subscription. |
| T43b | **Built 2026-12-15.** One subscription for all cycles, and the cut-off at the due date (decided 2026-12-15). Renewal refreshes the subscription's copy in place and issues the renewal invoice; no new subscription, no `Renewed`, no `ReplacedSubscriptionId`, `RenewalStoppedAt` or `RenewalStoppedReason`; extras get an **Ended** status; one renewal invoice per cycle (database rule). The last day to pay is the due date: the next day's run Expires the invoice (reason: not paid on time) and Cancels the subscription (not paid); no buffer. A First invoice without a trial is due 7 days after issue. Statuses renumbered Trialing 0, Pending 1, Active 2, Grace 3, Unpaid 4, Cancelled 5 (one-time conversion inside the migration, approved); Unpaid and Overdue are kept but unused. A switched-off plan cancels at renewal. Frontend: status labels, filters and messages. Reworks the T43 code and tests |
| T44 | Mid-period purchase of extra seats and features: extras invoice prorated from its issue date, granted only when Paid, expires 1 day after issue if unpaid. the T42 job skips Extras invoices, so T44 adds the 1-day rule to it |
| T44b | Reduce extras: the customer or an admin lowers the extras they hold, applying at the next renewal and never below usage (planned right after T44, decided 2026-12-15) |
| T45 | Admin actions: set a subscription's access state by hand (with reason); cancel an invoice and issue a replacement that keeps the due date; extend a due date (with reason). Extending a due date is the only way to give a customer more time (late payment is a future feature). Planned right after T43b |
| T46 | Plan change check: block plans whose limits are below current usage and list the mismatches |
| T46b | Change plan: the waiting subscription and its invoice, switching on payment, credit for unused days, expiry after 7 days, cancelling the request. |
| T46c | Restart a cancelled organization (decided 2026-12-15): an admin starts a new subscription for an organization with no current one (plan and extras chosen, First invoice with no trial, due 7 days, Pending until paid, cycle starts on the payment date). One admin screen, designed on the canvas and approved before the Vue code. Planned right after T43b |
| T46a | Plan edit impact warning: affected subscriptions, those that won't fit, features switched off, price changes |

### Notifications (after T43 and the rest of billing are complete)

| # | Task |
|---|---|
| T47 | Invoice notifications: invoice issued (the payment received email moved to T41, 2026-12-14) |
| T48 | Payment reminders before and after the due date; grace-ending and subscription-cancelled notices |
| T49 | Plan-change notices; the "email the organizations on this plan" option when saving a plan edit (owner only); the warning that a plan will no longer fit at the next renewal |

### Later (to be broken down when reached)

Card checkout (Stripe, then Polar) and webhooks; plan-change notices; organization billing portal API; Vue frontend; external product linking (paused).

### Open points, solve at the end

- **Switching off a whole region, or disabling a gateway in a region, bypasses the plan price checks (recorded 2026-12-11).** From the Regions screen this can take every price of a plan out of sale, or leave organizations subscribed there with no price to renew at, without the checks that switching off a single plan price has. The gateway screen already warns before disabling; the same plan protections (a plan keeps something to sell; subscribers keep a price to renew at) are to be added to these two actions.
- **Switching off a plan price, and what it affects: proposed 2026-12-11, to be discussed in a later task, not built.** Until then the code keeps the current rules (publishing needs an active price in the default region; switching off a price is never refused, only warned).
  - Publishing: at least one active, offered price in any region (active region, gateway switched on there); no default-region price required.
  - Switching off a price is refused when it is the plan's last active price; or when organizations are currently subscribed through that region and gateway (any row, including older replaced rows), it is the last active price in its region, and the default region has no active price.
  - Renewal price, first found wins whatever its currency: the organization's region with an online gateway (checkout order), then its region with Cash, then the default region with an online gateway, then the default region with Cash. None found: not renewed (non-renewal rule).
  - Issued invoices are never changed or checked: paid ones are records; unpaid ones stay payable at their own amount and gateway until their normal end; paying another way cancels and reissues at that gateway's price, found in the renewal order above (refused if none); mid-cycle extras use the subscription's copy.
  - The switch-off impact endpoint would say which refusal applies.
