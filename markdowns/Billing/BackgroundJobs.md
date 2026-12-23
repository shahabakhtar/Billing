# Background jobs: one way to show long work

**Date:** 2026-12-22
**Status:** Agreed, not built. Work starts after Company Suits linking (organization creation in Suits, branch `feature/billing-create-organization` in Company Suits).

## Why

Some work takes too long to finish inside one request and can fail halfway. The first case is creating an organization whose plan includes Suites. The company must also be created in Company Suits, the plan loaded there, and the owner invited. More jobs like this will come, so every kind of job uses the same screens and the same tables.

## What the admin sees

Design: the "Background jobs" section on the Customers page of the design canvas (https://claude.ai/artifact/G1WnXKbAswUAq8aGwLwRst#page-customers). The user liked it on 2026-12-22.

- **Card, bottom-right.** Opens when a job starts, only for the admin who started it. It shows the title, a progress bar and each step:
  - done: a tick and how long it took
  - running: a spinner
  - retrying: amber, with "Trying again in 20 s (attempt 2 of 5)"
  - failed: red, with the other system's own message
  - waiting: dashed
- **Minimize** turns the card into an **Activity** pill with a spinner and the running count. Clicking the pill opens the card again.
- **Closing** the card never stops the job. The job keeps running whether the card is open, minimized or closed.
- **Done** shows "Open organization". The app never changes page by itself.
- **Failed** shows **Retry** (only if the job type can be retried) and, for organization setup, **Link an existing organization**.
- **Activity button** next to the theme toggle, with a badge for running jobs. It opens the Activity panel (a side drawer).
  - Filters: All, Running, Needs attention. Jobs are grouped Running, Needs attention, Finished.
  - Each row: title, status, time and "Started by …" (to add to the design).
  - Footer: "Finished jobs stay here for 7 days", with Clear finished.
- **Phone:** the card goes across the bottom, and the panel opens full screen.

## Decisions

| Topic | Decision |
|---|---|
| Who sees jobs | Every signed-in admin sees every job. No permission is needed. |
| The pop-up card | Only for the admin who started the job (`StartedByUserId`). |
| Retry | Each job type says in code whether it can be retried. If it can't, there's no Retry button. |
| Remove from list / Clear finished | Sets `DismissedAt`. It hides the job for everyone. No per-person table. |
| Finished jobs | Shown for 7 days after `FinishedAt`, then hidden. The row is kept, as a record of who created what and what failed. |
| When a job finishes | Show Done. No automatic page change. |
| Live updates | SignalR only says "job X changed". The page then reads the job from the API, so a reload or a dropped connection shows the same state. If SignalR drops, the page checks every few seconds. |

## Tables (approved 2026-12-22)

### `BackgroundJobs`: one row per job

| Column | Type | Notes |
|---|---|---|
| `Id` | uuid | |
| `Type` | enum | e.g. `OrganizationSetup`. The front end picks the card's content from it. |
| `Status` | enum | `Queued`, `Running`, `NeedsAttention`, `Done` |
| `Title` | text | "Setting up Kestrel Logistics" |
| `OrganizationId` | uuid, nullable | The organization the job is about. |
| `StartedByUserId` | uuid | The admin who started it. |
| `CurrentStepOrder` | int | For "Step 2 of 5" and the bar. |
| `StepCount` | int | |
| `Data` | jsonb, nullable | Values only this job type needs (plan id, owner email). No secrets. |
| `HangfireJobId` | text, nullable | So a retry doesn't queue a second run. |
| `CreatedAt` | timestamptz | |
| `StartedAt`, `FinishedAt` | timestamptz, nullable | `FinishedAt` drives the 7 days. |
| `DismissedAt` | timestamptz, nullable | Removed from the list. |
| `xmin` | concurrency token | So the job and a retry can't overwrite each other. |

### `BackgroundJobSteps`: one row per step

| Column | Type | Notes |
|---|---|---|
| `Id` | uuid | |
| `BackgroundJobId` | uuid, FK | Deleted with its job. |
| `Order` | int | |
| `Key` | text | Fixed code name, e.g. `CreateSuitesCompany`. The code finds a step by this, never by its label. |
| `Label` | text | "Create the company in Company Suits" |
| `Status` | enum | `Waiting`, `Running`, `Retrying`, `Failed`, `Done` |
| `Attempts` | int | |
| `NextAttemptAt` | timestamptz, nullable | |
| `Detail` | text, nullable | The grey line under a step. |
| `Error` | text, nullable | The red line under a failed step. |
| `StartedAt`, `FinishedAt` | timestamptz, nullable | |

### Rules, in `AppDbContext` (never raw SQL in a migration)

- Unique `(BackgroundJobId, Order)`.
- Index `(CreatedAt desc)` for the Activity list.
- Index `(OrganizationId)`.
- Unique `(Type, OrganizationId)` while the status is `Queued`, `Running` or `NeedsAttention`. This stops two setup jobs for the same organization, from a double click or Retry pressed twice.

### Kept out of these tables on purpose

- **The Company Suits organization id.** It goes into the existing `OrganizationApplications` link, as manual linking does. A retry of the create step first asks Company Suits by our organization id, so no second company is made.
- **The invitation link.** It goes straight into the email outbox, because it works like a password.

## The first job: organization setup

It starts when an organization is created with a plan that includes Suites. The billing part is saved first, in one transaction. Only the Company Suits part runs in the job.

1. Organization, subscription and first invoice saved
2. Create the company in Company Suits
3. Load the plan and its limits
4. Invite the owner in Company Suits
5. Email the owner the invitation link ("Company Suits is ready"; Company Suits sends no email of its own)

- **Company Suits doesn't answer** (timeout, not reachable): the step retries by itself, with waits that grow between attempts.
- **Company Suits refuses** (a 4xx with a message): the job stops as Needs attention and shows the message.
- **Retry** starts again from the failed step. Finished steps are not repeated.

The exact steps and their wording follow what Company Suits finally offers in `feature/billing-create-organization`.

## Where the code goes

Everything for this feature, events and job classes included, goes in a subfolder of each layer:

| Layer | Folder |
|---|---|
| Core | `Core/Domain/Entities/BackgroundJobs/` |
| Application | `Application/BackgroundJobs/` (service, DTOs, specifications, repository interfaces, job types, setup steps) |
| Infrastructure | `Infrastructure/BackgroundJobs/` (repositories, SignalR event sender) |
| WebApi | `WebApi/BackgroundJobs/` (controller, SignalR hub, Hangfire job classes) |
| Front end | `src/views/admin/background-jobs/` and `src/components/background-jobs/` |

- Job classes do **not** go in the existing `WebApi/HangfireJobs/`, which holds the unrelated recurring jobs and stays as it is.
- **To confirm when work starts:** the user mentioned the name `AppJobs`. Hangfire already has a class called `BackgroundJob`, so naming the folders and the entity `AppJobs` / `AppJob` would avoid the clash. Decide the name before the first file.

## Order of work

1. **Backend base:** the tables, the job service, the endpoints (list, one job, retry, remove), the SignalR hub, and the 7-day hiding.
2. **The organization setup job and its steps**, tested against a fake Company Suits.
3. **Front end:** the store, card, pill, Activity button and panel, and starting the job from Create organization.
4. **Design first:** add "Started by …" to the panel rows before the front-end work.

## Still open

- The folder and class name: `BackgroundJobs` or `AppJobs` (above).
- Whether Retry and Link an existing organization should later need `create_organizations`. For now, anyone who sees the job can use them.
