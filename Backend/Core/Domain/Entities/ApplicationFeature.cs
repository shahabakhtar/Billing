using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities;

public enum FeatureKind
{
    Boolean = 0,
    Quota = 1
}

public class ApplicationFeature : IEntity
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public FeatureKind Kind { get; set; }
    public string UnitLabel { get; set; } = string.Empty;
    /// <summary>Every plan that includes the application must include this feature.</summary>
    public bool IsMandatory { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

public static class ApplicationFeatures
{
    public const string UsersCode = "users";

    public static readonly Guid SuitesUsersId = Guid.Parse("b3f1c6a2-8d47-4e15-9a0c-5e2d7f4b1a91");
    public static readonly Guid TimeLinksUsersId = Guid.Parse("c8a4e2d1-3b69-4f70-8e5a-1d6c9b2f7e03");
    public static readonly Guid MattermostUsersId = Guid.Parse("d2e7b9f4-6c18-4a35-b1d0-9f3a8e5c2b47");

    public static ApplicationFeature[] FeatureSet() =>
    [
        Users(SuitesUsersId, Applications.SuitesId),
        Users(TimeLinksUsersId, Applications.TimeLinksId),
        Users(MattermostUsersId, Applications.MattermostId)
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
        IsActive = true,
        SortOrder = 0
    };
}
