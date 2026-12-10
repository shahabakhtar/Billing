namespace Billing.Core.Domain.Entities;

public static class ApplicationFeatures
{
    public const string UsersCode = "users";

    #region Suites
    public static readonly Guid SuitesUsersId = Guid.Parse("b3f1c6a2-8d47-4e15-9a0c-5e2d7f4b1a91");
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
        #endregion

        #region TimeLinks
        Users(TimeLinksUsersId, Applications.TimeLinksId),
        Boolean(TimeLinksBlurScreenshotsId, BlurScreenshotsCode, "Blur Screenshots", "Setting to blur captured screenshots to protect sensitive on-screen content.", 1),
        Boolean(TimeLinksAiDaySummaryId, AiDaySummaryCode, "AI Day Summary", "AI-generated summaries of each member's daily activity and work.", 2),
        Boolean(TimeLinksRetentionPeriodId, RetentionPeriodCode, "Retention Period", "Storage retention settings: how long screenshots and activity data are kept before deletion.", 3),
        Boolean(TimeLinksClientManagementId, ClientManagementCode, "Client Management", "Client pages and APIs: create, edit, archive and list clients.", 4),
        Boolean(TimeLinksProjectManagementId, ProjectManagementCode, "Project Management", "Project administration: create projects, assign members, set budgets and manage project settings.", 5),
        #endregion

        #region Mattermost
        Users(MattermostUsersId, Applications.MattermostId)
        #endregion
    ];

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

    private static ApplicationFeature Boolean(Guid id, string code, string name, string description, int sortOrder) => new()
    {
        Id = id,
        ApplicationId = Applications.TimeLinksId,
        Code = code,
        Name = name,
        Description = description,
        Kind = FeatureKind.Boolean,
        UnitLabel = string.Empty,
        IsMandatory = false,
        SortOrder = sortOrder
    };
}
