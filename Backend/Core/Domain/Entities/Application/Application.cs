using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities;

public class Application : IEntity
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public List<ApplicationFeature> Features { get; set; } = [];
}

public static class Applications
{
    public static readonly Guid SuitesId = Guid.Parse("4f8c2a10-6b3e-4d91-9c27-1a5e8f0b2d44");
    public static readonly Guid TimeLinksId = Guid.Parse("7c1e9b32-0d54-4a68-b7f1-3e6a9c2d8f10");
    public static readonly Guid MattermostId = Guid.Parse("9e2d4c76-5a18-4f03-8b6e-2c7d1a9f4e55");

    public static Application[] ApplicationSet() =>
    [
        Item(SuitesId, "suites", "Suites", "Suites application.", 1),
        Item(TimeLinksId, "timelinks", "TimeLinks", "TimeLinks application.", 2),
        Item(MattermostId, "mattermost", "Mattermost", "Mattermost application.", 3)
    ];

    private static Application Item(Guid id, string code, string name, string description, int sortOrder) => new()
    {
        Id = id,
        Code = code,
        Name = name,
        Description = description,
        IsActive = true,
        SortOrder = sortOrder
    };
}
