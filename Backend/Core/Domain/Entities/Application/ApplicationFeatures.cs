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
