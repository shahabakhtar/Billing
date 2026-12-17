using Billing.Core.Domain.Common;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.DTO.Invoices;

/// <summary>Invoice detail for the public payment page. No auth — the invoice UUID is the access token.</summary>
public sealed class PublicInvoiceDto
{
    public Guid InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string OrganizationName { get; set; } = string.Empty;
    public string PlanName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public Currency Currency { get; set; }
    public string AmountFormatted { get; set; } = string.Empty;
    public DateOnly DueOn { get; set; }
    public InvoiceStatus Status { get; set; }
    public bool IsPaid { get; set; }
}
