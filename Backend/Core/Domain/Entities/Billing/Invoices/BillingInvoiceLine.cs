using Billing.Core.Domain.Common;

namespace Billing.Core.Domain.Entities.Billing;

public enum InvoiceLineType
{
    Plan = 0,
    ExtraUnits = 1,
    Manual = 2,
    /// <summary>Unused paid days of a replaced plan; the only line type with a negative amount.</summary>
    Credit = 3
}

public class BillingInvoiceLine : IEntity, ITenant, IFinancialRecord
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid BillingInvoiceId { get; set; }
    public InvoiceLineType LineType { get; set; }
    public Guid? ApplicationId { get; set; }
    public Guid? ApplicationFeatureId { get; set; }
    public string Description { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitAmount { get; set; }
    public decimal LineTotal { get; set; }
    public DateOnly? PeriodStart { get; set; }
    public DateOnly? PeriodEnd { get; set; }
    public int SortOrder { get; set; }
    public Guid? TenantFeatureAdjustmentId { get; set; }
}
