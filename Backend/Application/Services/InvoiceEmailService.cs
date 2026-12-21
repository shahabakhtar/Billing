using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Application.Emails;
using Billing.Application.Exceptions;
using Billing.Application.Helpers;
using Billing.Application.Specifications;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;
using Billing.Core.Domain.Entities.Emails;

namespace Billing.Application.Services;

/// <summary>Emails an unpaid invoice to the organization's owner again, for an owner who lost or deleted the first email.</summary>
public class InvoiceEmailService
{
    public const string NotUnpaidMessage = "Only an unpaid invoice can be emailed again.";
    public const string StillWaitingMessage = "An email of this invoice is still waiting to be sent. Try again once it has gone out.";

    private readonly IInvoiceRepository _invoices;
    private readonly IGatewayRepository _gateways;
    private readonly IOrganizationRepository _organizations;
    private readonly IEmailOutboxRepository _emailLog;
    private readonly ICompanyProfileRepository _company;
    private readonly IEmailService _emails;
    private readonly PolarPaymentService _polar;

    public InvoiceEmailService(
        IInvoiceRepository invoices, IGatewayRepository gateways, IOrganizationRepository organizations, IEmailOutboxRepository emailLog,
        ICompanyProfileRepository company, IEmailService emails, PolarPaymentService polar)
    {
        _invoices = invoices;
        _gateways = gateways;
        _organizations = organizations;
        _emailLog = emailLog;
        _company = company;
        _emails = emails;
        _polar = polar;
    }

    /// <summary>A Polar invoice gets its Pay now button, a Cash one the cash instructions; the PDF is attached to both.</summary>
    public async Task<ResendInvoiceEmailResultDto> Resend(Guid invoiceId, CancellationToken cancellationToken = default)
    {
        var invoice = await _invoices.GetBySpec(new InvoiceSpecification { Id = invoiceId, IgnoreQueryFilters = true })
            ?? throw new NotFoundException("Invoice", invoiceId);
        if (invoice.Status is not (InvoiceStatus.Open or InvoiceStatus.Overdue or InvoiceStatus.PartiallyPaid))
            throw new UserVisibleException(NotUnpaidMessage, showToast: true);
        if (await _emailLog.GetBySpec(new EmailOutboxSpecification { AttachedInvoiceId = invoiceId, Status = EmailOutboxStatus.Pending }) != null)
            throw new UserVisibleException(StillWaitingMessage, showToast: true);

        var organization = await _organizations.GetBySpec(new OrganizationSpecification { Id = invoice.TenantId, IncludeDetails = true, IgnoreQueryFilters = true })
            ?? throw new NotFoundException("Organization", invoice.TenantId);
        var owner = organization.Detail?.OwnerUser
            ?? throw new UserVisibleException("The organization has no owner to send the email to.", showToast: true);
        var ownerName = $"{owner.FirstName} {owner.LastName}".Trim();
        // Without a gateway there is no online pay page, so the owner gets the cash instructions.
        var gateway = invoice.BillingGatewayId == null ? null : await _gateways.GetBySpec(new GatewaySpecification { Id = invoice.BillingGatewayId });

        if (gateway is null or { IsCash: true })
            await _emails.QueueAsync(owner.Email, ownerName, await CashEmailAsync(invoice, owner.FirstName, organization.Name, cancellationToken), invoice.Id);
        else
            await _polar.QueueInvoiceEmailAsync(invoice, owner.Email, ownerName, owner.FirstName, organization.Name, cancellationToken);
        await _invoices.SaveChangesAsync(cancellationToken);

        return new ResendInvoiceEmailResultDto { ToEmail = owner.Email, ToName = ownerName };
    }

    #region Private helpers

    private async Task<CashInvoiceEmail> CashEmailAsync(BillingInvoice invoice, string firstName, string organizationName, CancellationToken cancellationToken)
        => new(
            firstName,
            organizationName,
            invoice.PlanNameSnapshot,
            invoice.Number,
            CurrencyRules.Format(invoice.Total, invoice.Currency),
            invoice.DueOn,
            WelcomeEmailCompany.From(await _company.GetProfileAsync(cancellationToken)));

    #endregion
}
