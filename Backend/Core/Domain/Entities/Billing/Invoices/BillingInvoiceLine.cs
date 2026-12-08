using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public enum InvoiceLineType
{
    BasePlan = 0,
    ExtraQuota = 1,
    UpgradeNewProrated = 2,
    UpgradeCredit = 3,
    CarryoverCredit = 4,
    Tax = 5,
    Other = 6
}

public class BillingInvoiceLine : IEntity, ITenant, IFinancialRecord
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid BillingInvoiceId { get; set; }
    public InvoiceLineType LineType { get; set; }
    public string? Description { get; set; }
    public int Quantity { get; set; }
    public decimal UnitAmount { get; set; }
    public decimal LineTotal { get; set; }
    public Guid? TenantFeatureAdjustmentId { get; set; }
}
