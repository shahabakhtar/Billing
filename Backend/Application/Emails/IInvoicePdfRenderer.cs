namespace Billing.Application.Emails;

/// <summary>Builds an invoice's PDF from the invoice record whenever it is needed; nothing is stored.</summary>
public interface IInvoicePdfRenderer
{
    /// <summary>Null when there is no such invoice.</summary>
    Task<EmailAttachment?> RenderAsync(Guid invoiceId, CancellationToken cancellationToken = default);
}
