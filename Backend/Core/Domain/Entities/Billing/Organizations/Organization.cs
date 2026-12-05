using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public class Organization : IEntity
{
    public static readonly Guid DefaultOrganizationId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public Guid? SuitesOrganizationId { get; set; }
    public Guid? TimeLinksOrganizationId { get; set; }
    public Guid? MattermostOrganizationId { get; set; }

    public OrganizationDetail? Detail { get; set; }
    public OrganizationSettings? Settings { get; set; }
}
