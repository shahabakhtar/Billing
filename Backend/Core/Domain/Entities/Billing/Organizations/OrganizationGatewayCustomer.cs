using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

/// <summary>Stores the external customer id that a payment gateway assigned to this organization.</summary>
public class OrganizationGatewayCustomer : IEntity
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid BillingGatewayId { get; set; }
    public string ExternalCustomerId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    public Organization? Organization { get; set; }
    public BillingGateway? Gateway { get; set; }
}
