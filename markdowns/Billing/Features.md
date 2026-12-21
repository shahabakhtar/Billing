# Features

This file is the map of what the billing application sells and the code that runs each part. Amounts are calculated here. Polar and Cash only collect the invoice this system already built. Plan create does not create a Polar or Stripe product.

## How a sold feature works

A feature is a limit or a switch on an application. The same feature moves through four places:

| Step | Record | What it holds |
|---|---|---|
| 1 | `ApplicationFeature` | The catalog row: code, name, kind (`Quota` or on/off), unit. Seeded in `ApplicationFeatures.cs`. |
| 2 | `BillingPlanFeature` | The plan's copy: included quantity, whether extras can be bought, step and maximum. |
| 3 | `SubscriptionPlanFeature` | The copy frozen on the running subscription. Later plan edits do not change it until renewal. |
| 4 | `TenantFeatureAdjustment` | Extra packs bought on top of the included quantity. They stay pending until the invoice is paid. |

The purchased limit is the included quantity plus the active extras. Live usage in Suites, TimeLinks, or Mattermost is not counted yet, so a plan is not refused for being too small.

Quota features bill extras in whole packs (`AdditionalQuantityStep`), up to `MaxAdditionalQuantity`. The plan price is one line for the included quantity. Extras are a second line: packs × extra unit price. On/off features have no quantity and no extra price.

Code: `Backend/Core/Domain/Entities/Application/ApplicationFeatures.cs`, `Backend/Core/Domain/Billing/BillingPricing.cs`, `Backend/Application/Helpers/SubscriptionPlanCopy.cs`, `Backend/Application/Helpers/FirstSubscription.cs`, `Backend/Application/Helpers/RenewalSubscription.cs`.

## Seeded applications and features

`ApplicationsSeeder` runs at startup. It inserts any application or feature from code that is not in the database yet, and it updates the name, description, kind, unit, parent, and sort order of ones that already exist. It never deletes a row, and it never changes whether an admin has disabled a feature.

The lists below are `Applications.ApplicationSet()` and `ApplicationFeatures.FeatureSet()`.

| Application | Code | Id |
|---|---|---|
| Suites | `suites` | `4f8c2a10-6b3e-4d91-9c27-1a5e8f0b2d44` |
| TimeLinks | `timelinks` | `7c1e9b32-0d54-4a68-b7f1-3e6a9c2d8f10` |
| Mattermost | `mattermost` | `9e2d4c76-5a18-4f03-8b6e-2c7d1a9f4e55` |

### Suites

| Feature | Code | Kind | Unit | Parent | Mandatory |
|---|---|---|---|---|---|
| Users | `users` | Quota | user | | Yes |
| Projects | `projects` | Quota | projects | | |
| Boards | `boards` | Quota | boards | Projects | |
| Client Management | `client_management` | On/off | | Projects | |
| Leaves | `leaves` | On/off | | | |
| Attendance | `attendance` | On/off | | | |
| Reimbursements | `reimbursements` | On/off | | | |
| Assets | `assets` | On/off | | | |
| Jobs | `jobs` | On/off | | | |
| Calendar | `calendar` | On/off | | | |
| Evaluations | `evaluations` | On/off | | | |
| Resourcing | `resourcing` | On/off | | | |
| Integrations | `integrations` | On/off | | | |

Seeded descriptions:

- **Users.** People who can sign in to the application.
- **Projects.** Maximum projects.
- **Boards.** Boards module and the maximum number of boards.
- **Client Management.** Client pages: create, edit, archive and list clients.
- **Leaves.** Leave management module.
- **Attendance.** Attendance module.
- **Reimbursements.** Reimbursements module.
- **Assets.** Assets module.
- **Jobs.** Jobs and recruitment module.
- **Calendar.** Calendar module.
- **Evaluations.** Evaluations module.
- **Resourcing.** Resourcing module.
- **Integrations.** TimeLinks and Google Calendar integrations.

### TimeLinks

| Feature | Code | Kind | Unit | Mandatory |
|---|---|---|---|---|
| Users | `users` | Quota | user | Yes |
| Blur Screenshots | `blur_screenshots` | On/off | | |
| AI Day Summary | `ai_day_summary` | On/off | | |
| Retention Period | `retention_period` | On/off | | |
| Client Management | `client_management` | On/off | | |
| Project Management | `project_management` | On/off | | |

Seeded descriptions:

- **Users.** People who can sign in to the application.
- **Blur Screenshots.** Setting to blur captured screenshots to protect sensitive on-screen content.
- **AI Day Summary.** AI-generated summaries of each member's daily activity and work.
- **Retention Period.** Storage retention settings: how long screenshots and activity data are kept before deletion.
- **Client Management.** Client pages and APIs: create, edit, archive and list clients.
- **Project Management.** Project administration: create projects, assign members, set budgets and manage project settings.

### Mattermost

| Feature | Code | Kind | Unit | Mandatory |
|---|---|---|---|---|
| Users | `users` | Quota | user | Yes |

Seeded description: people who can sign in to the application.

`UnrestrictedPlanSeeder` then puts every seeded application and feature on the Unrestricted plan, switched on. Quota features are unlimited. The plan has a 0 Cash price in every region.

### Complete seed code

`Backend/Core/Domain/Entities/Application/ApplicationFeatures.cs` is the file the seeder copies. There is no `Features.cs`.

```csharp
namespace Billing.Core.Domain.Entities;

public static class ApplicationFeatures
{
    public const string UsersCode = "users";

    #region Suites
    public const string ProjectsCode = "projects";
    public const string BoardsCode = "boards";
    public const string LeavesCode = "leaves";
    public const string AttendanceCode = "attendance";
    public const string ReimbursementsCode = "reimbursements";
    public const string AssetsCode = "assets";
    public const string JobsCode = "jobs";
    public const string CalendarCode = "calendar";
    public const string EvaluationsCode = "evaluations";
    public const string ResourcingCode = "resourcing";
    public const string IntegrationsCode = "integrations";

    public static readonly Guid SuitesUsersId = Guid.Parse("b3f1c6a2-8d47-4e15-9a0c-5e2d7f4b1a91");
    public static readonly Guid SuitesProjectsId = Guid.Parse("9dc77ad8-f286-4b1b-8c54-d715d4dcea18");
    public static readonly Guid SuitesBoardsId = Guid.Parse("7b3eff1b-e3ee-4ccc-a677-6ad91d6a78f5");
    public static readonly Guid SuitesLeavesId = Guid.Parse("455ad1dd-e32e-442b-b437-a418c8fe0d74");
    public static readonly Guid SuitesAttendanceId = Guid.Parse("f1f97683-73ad-43ad-b725-1009f6a9e8a1");
    public static readonly Guid SuitesReimbursementsId = Guid.Parse("5aade2ae-5624-4355-b813-2a6560666928");
    public static readonly Guid SuitesAssetsId = Guid.Parse("94a2e5c4-dc0e-4a95-b054-dde907b61183");
    public static readonly Guid SuitesJobsId = Guid.Parse("914f020b-3255-49e7-9121-f0ca9d9d06fb");
    public static readonly Guid SuitesCalendarId = Guid.Parse("ca01e3eb-8c21-482f-8ebe-4bc1e63f165e");
    public static readonly Guid SuitesEvaluationsId = Guid.Parse("e045fdeb-81ca-47ad-bfb9-10a31d097cc1");
    public static readonly Guid SuitesResourcingId = Guid.Parse("4590948e-97ad-4059-963a-768a9b6bd646");
    public static readonly Guid SuitesIntegrationsId = Guid.Parse("fc102d41-8cd0-4d5b-bc0c-6531c5b20cd3");
    public static readonly Guid SuitesClientManagementId = Guid.Parse("6a1f3c9d-2b74-4e88-a5d1-7c3e9f04b812");
    #endregion

    #region TimeLinks
    public const string BlurScreenshotsCode = "blur_screenshots";
    public const string AiDaySummaryCode = "ai_day_summary";
    public const string RetentionPeriodCode = "retention_period";
    public const string ClientManagementCode = "client_management";
    public const string ProjectManagementCode = "project_management";

    public static readonly Guid TimeLinksUsersId = Guid.Parse("c8a4e2d1-3b69-4f70-8e5a-1d6c9b2f7e03");
    public static readonly Guid TimeLinksBlurScreenshotsId = Guid.Parse("b7e1a4c2-3f58-4d19-8a60-1c5e9b2d7f04");
    public static readonly Guid TimeLinksAiDaySummaryId = Guid.Parse("c8f2b5d3-4069-4e2a-9b71-2d6f0c3e8a15");
    public static readonly Guid TimeLinksRetentionPeriodId = Guid.Parse("d903c6e4-5170-4f3b-ac82-3e701d4f9b26");
    public static readonly Guid TimeLinksClientManagementId = Guid.Parse("ea14d7f5-6281-404c-bd93-4f812e50ac37");
    public static readonly Guid TimeLinksProjectManagementId = Guid.Parse("fb25e806-7392-415d-8e04-50923f61bd48");
    #endregion

    #region Mattermost
    public static readonly Guid MattermostUsersId = Guid.Parse("d2e7b9f4-6c18-4a35-b1d0-9f3a8e5c2b47");
    #endregion

    public static ApplicationFeature[] FeatureSet() =>
    [
        #region Suites
        Users(SuitesUsersId, Applications.SuitesId),
        Quota(SuitesProjectsId, Applications.SuitesId, ProjectsCode, "Projects", "Maximum projects.", "projects", 1),
        ChildOf(SuitesProjectsId, Quota(SuitesBoardsId, Applications.SuitesId, BoardsCode, "Boards", "Boards module and the maximum number of boards.", "boards", 2)),
        ChildOf(SuitesProjectsId, Boolean(SuitesClientManagementId, Applications.SuitesId, ClientManagementCode, "Client Management", "Client pages: create, edit, archive and list clients.", 3)),
        Boolean(SuitesLeavesId, Applications.SuitesId, LeavesCode, "Leaves", "Leave management module.", 4),
        Boolean(SuitesAttendanceId, Applications.SuitesId, AttendanceCode, "Attendance", "Attendance module.", 5),
        Boolean(SuitesReimbursementsId, Applications.SuitesId, ReimbursementsCode, "Reimbursements", "Reimbursements module.", 6),
        Boolean(SuitesAssetsId, Applications.SuitesId, AssetsCode, "Assets", "Assets module.", 7),
        Boolean(SuitesJobsId, Applications.SuitesId, JobsCode, "Jobs", "Jobs and recruitment module.", 8),
        Boolean(SuitesCalendarId, Applications.SuitesId, CalendarCode, "Calendar", "Calendar module.", 9),
        Boolean(SuitesEvaluationsId, Applications.SuitesId, EvaluationsCode, "Evaluations", "Evaluations module.", 10),
        Boolean(SuitesResourcingId, Applications.SuitesId, ResourcingCode, "Resourcing", "Resourcing module.", 11),
        Boolean(SuitesIntegrationsId, Applications.SuitesId, IntegrationsCode, "Integrations", "TimeLinks and Google Calendar integrations.", 12),
        #endregion

        #region TimeLinks
        Users(TimeLinksUsersId, Applications.TimeLinksId),
        Boolean(TimeLinksBlurScreenshotsId, Applications.TimeLinksId, BlurScreenshotsCode, "Blur Screenshots", "Setting to blur captured screenshots to protect sensitive on-screen content.", 1),
        Boolean(TimeLinksAiDaySummaryId, Applications.TimeLinksId, AiDaySummaryCode, "AI Day Summary", "AI-generated summaries of each member's daily activity and work.", 2),
        Boolean(TimeLinksRetentionPeriodId, Applications.TimeLinksId, RetentionPeriodCode, "Retention Period", "Storage retention settings: how long screenshots and activity data are kept before deletion.", 3),
        Boolean(TimeLinksClientManagementId, Applications.TimeLinksId, ClientManagementCode, "Client Management", "Client pages and APIs: create, edit, archive and list clients.", 4),
        Boolean(TimeLinksProjectManagementId, Applications.TimeLinksId, ProjectManagementCode, "Project Management", "Project administration: create projects, assign members, set budgets and manage project settings.", 5),
        #endregion

        #region Mattermost
        Users(MattermostUsersId, Applications.MattermostId)
        #endregion
    ];

    private static ApplicationFeature ChildOf(Guid parentId, ApplicationFeature feature)
    {
        feature.ParentFeatureId = parentId;
        return feature;
    }

    private static ApplicationFeature Users(Guid id, Guid applicationId) => new()
    {
        Id = id,
        ApplicationId = applicationId,
        Code = UsersCode,
        Name = "Users",
        Description = "People who can sign in to the application.",
        Kind = FeatureKind.Quota,
        UnitLabel = "user",
        IsMandatory = true,
        SortOrder = 0
    };

    private static ApplicationFeature Quota(
        Guid id, Guid applicationId, string code, string name, string description, string unitLabel, int sortOrder) => new()
    {
        Id = id,
        ApplicationId = applicationId,
        Code = code,
        Name = name,
        Description = description,
        Kind = FeatureKind.Quota,
        UnitLabel = unitLabel,
        IsMandatory = false,
        SortOrder = sortOrder
    };

    private static ApplicationFeature Boolean(Guid id, Guid applicationId, string code, string name, string description, int sortOrder) => new()
    {
        Id = id,
        ApplicationId = applicationId,
        Code = code,
        Name = name,
        Description = description,
        Kind = FeatureKind.Boolean,
        UnitLabel = string.Empty,
        IsMandatory = false,
        SortOrder = sortOrder
    };
}
```

Screens: `FrontEnd/src/views/admin/applications/`. API: `AdminApplicationsController` (`api/admin/applications`). Service: `ApplicationService`. A scheduled enable or disable is applied by `FeatureScheduleWorker`.

## Billing work

| Area | Where it stands | Main code |
|---|---|---|
| Sign-in, invitations, password reset | Built | `AuthController`, `InvitationController`, `PasswordController`, `AuthService`, `InvitationService`, `PasswordService` |
| Admin users and roles | Built | `AdminUsersController`, `AdminRolesController`, `AdminUserService`, `RoleService`. Screens under `FrontEnd/src/views/admin/users` and `roles` |
| Company profile | Built | `AdminCompanyProfileController`, `CompanyProfileService`. Screen `settings/pages/CompanyProfileView.vue` |
| Regions, countries, gateways | Built. Cash, Polar, and Stripe exist as gateways. Only Cash and Polar collect money | `AdminRegionsController`, `AdminGatewaysController`, `RegionService`, `GatewayService`. Screen `regions` and `gateways` |
| Plans, versions, prices, publish | Built. One active price per region and gateway. Publishing and switching a plan off are scheduled by `PlanPublishScheduleWorker` | `AdminPlansController`, `PlanService`, `PlanPriceService`, `PlanPublishService`. Screens under `FrontEnd/src/views/admin/plans` |
| Organizations and the first subscription | Built. Creating an organization issues the first invoice with the Cash price | `AdminOrganizationsController`, `OrganizationService`, `FirstSubscription`. Screens `organizations` |
| Choose or change plan | Built for Cash. Credit for unused days applies only when the old subscription was Active | `ChoosePlanService`, `PlanChangeCredit`. Screen `OrganizationChoosePlanView.vue` |
| Invoices | Built. List, PDF, receipt, extend due date, cancel, record a Cash payment, resend a Polar pay email | `AdminInvoicesController`, `InvoiceReadService`, `InvoiceActionService`, `PaymentService`. Screens `invoices` |
| Renewal | Built. The daily job is `SubscriptionLifecycleWorker` → `RenewalService`. A total of 0 is marked Paid immediately | `RenewalService`, `RenewalSubscription`, `RenewalTerms` |
| Unpaid invoices | Built. Open or Overdue First and Renewal invoices past their due date expire. The subscription is cancelled as not paid | `SubscriptionLifecycleService` |
| Plan switched off at renewal | Built. The subscription is cancelled as stopped by admin and the owner gets `SubscriptionEnded` | `RenewalService`, `SubscriptionEnded.razor` |
| Polar checkout | Built for the first card. The pay email links to `/pay/{invoiceId}`. That page creates the checkout when the customer clicks Pay | `InvoicePaymentController`, `PolarPaymentService`, `PolarClient`, `PolarInvoice.razor` |
| Polar saved-card renewal | Built. A saved card and a Polar price in the region issue the Polar invoice and charge it. No saved card, or no Polar customer, stays on the Cash invoice | `RenewalService.HasSavedPaymentMethod` path, `PolarPaymentService.ChargeRenewalAsync`, `PolarClient` |
| Polar webhook | Built. `POST /api/webhooks/polar`. Only a verified `order.paid` marks the invoice Paid | `PolarWebhookController`, `PolarWebhookService` |
| Stripe | Gateway and empty settings only. No charge, checkout, or webhook | `Payment:Stripe` in `appsettings.json` |
| Mid-cycle extras | Not built. Extras are chosen with the plan or carried into the next renewal | Roadmap T44 |
| Entitlement checks against live usage | Not built. The fit check on choose-plan returns OK | Roadmap T35 |
| Linking a plan to a Polar or Stripe catalog product | Paused. One reusable Polar product is used, and each order sends its own amount | `tasks/14-external-product-linking.md` |

## Renewal, in the order the job uses

`SubscriptionLifecycleWorker` calls `RenewalService.RenewDueSubscriptions` for current subscriptions whose period has ended.

1. The organization is inactive. The subscription is cancelled. No email.
2. The plan is inactive. The subscription is cancelled as stopped by admin. The owner is emailed.
3. The organization has a Polar customer id, Polar has a saved card, and the plan has a Polar price in the organization's region. The renewal invoice uses that Polar price. After it is saved, the saved card is charged.
4. Anything else. The renewal invoice uses the Cash price. The owner gets the renewal email and pays by bank transfer or cash.

A Polar charge ends in one of four ways. The invoice stays open until `order.paid`, except a zero total, which is already Paid.

| Polar result | What the owner gets |
|---|---|
| Paid | Nothing yet. The webhook marks the invoice Paid and the subscription Active |
| Bank must confirm the payment | `PolarActionRequired` with Polar's portal link. Needs `Payment:Polar:OrgSlug` |
| Card declined | `PolarPaymentFailed` with a Pay now link to `/pay/{invoiceId}` |
| Off-session charges are not enabled, or Polar cannot be reached | The ordinary Polar invoice email with the same Pay now link |

The call sequence is in [PolarPayment.md](./PolarPayment.md). When each case is used is in [PolarPaymentWorkflow.md](./PolarPaymentWorkflow.md).

## Background jobs

They run only while the API process is running. Email has its own worker; the other three are Hangfire jobs, set up in `Backend/WebApi/HangfireJobs/`. Hangfire keeps its tables in the `hangfire` schema of the billing database. There is no dashboard yet.

| Job | Runs every | What it does |
|---|---|---|
| `EmailOutboxWorker` | 5 seconds | Sends queued email |
| `enable-expired-features` | minute | Enables a disabled feature once its end time has passed |
| `publish-scheduled-plans` | minute | Publishes or switches off a plan at the scheduled time |
| `subscription-lifecycle` | hour, and at startup | Expires unpaid invoices, then renews due subscriptions |

## Where the pieces sit

```text
Backend/Core            Entities and billing rules (prices, periods, credit)
Backend/Application     Services, email models, specifications
Backend/Infrastructure  Database, Polar HTTP client, email templates and email worker
Backend/WebApi          Controllers, Hangfire jobs and appsettings
FrontEnd/src/views/admin   Admin screens
```
