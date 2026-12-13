using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public class OrganizationSettings : IEntity, ITenant
{
    public const string DefaultDateFormat = "dd MMM yyyy";
    public const string DefaultTimeFormat = "HH:mm";
    public const string DefaultDateTimeFormat = "dd MMM yyyy HH:mm";

    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Organization Organization { get; set; } = null!;

    public Currency DefaultCurrency { get; set; }
    public string TimeZone { get; set; } = "UTC";
    public string DateFormat { get; set; } = string.Empty;
    public string TimeFormat { get; set; } = string.Empty;
    public string DateTimeFormat { get; set; } = string.Empty;

    public DateTime? UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
}
