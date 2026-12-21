using Billing.Application.Abstractions;
using Billing.Application.Config;
using Billing.Core.Domain.Entities;
using Billing.Application.DTO.Invoices;
using Billing.Application.Emails;
using Billing.Application.Exceptions;
using Billing.Application.Specifications;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Billing.Application.Services;

public sealed class PolarPaymentService
{
    private readonly IInvoiceRepository _invoices;
    private readonly IOrganizationRepository _organizations;
    private readonly IGatewayRepository _gateways;
    private readonly IPolarClient _polar;
    private readonly IEmailService _emails;
    private readonly AdminPortalConfig _portal;
    private readonly ICompanyProfileRepository _company;
    private readonly ILogger<PolarPaymentService> _logger;

    public PolarPaymentService(
        IInvoiceRepository invoices,
        IOrganizationRepository organizations,
        IGatewayRepository gateways,
        IPolarClient polar,
        IEmailService emails,
        IOptions<AdminPortalConfig> portal,
        ICompanyProfileRepository company,
        ILogger<PolarPaymentService> logger)
    {
        _invoices = invoices;
        _organizations = organizations;
        _gateways = gateways;
        _polar = polar;
        _emails = emails;
        _portal = portal.Value;
        _company = company;
        _logger = logger;
    }

    /// <summary>
    /// Queues a Polar invoice email for the organization's owner. Called at invoice issuance when the invoice
    /// gateway is Polar. The caller saves the email in the same transaction as the invoice.
    /// </summary>
    public async Task QueueInvoiceEmailAsync(BillingInvoice invoice, string ownerEmail, string ownerName, string ownerFirstName, string organizationName, CancellationToken ct = default)
    {
        var company = await _company.GetProfileAsync(ct);
        var address = company?.Address == null ? string.Empty : company.Address.ToText(company.Address.Country?.Name);
        var companyDetails = new WelcomeEmailCompany(
            company?.Name ?? string.Empty, company?.Email ?? string.Empty, company?.PhoneNumber ?? string.Empty, address);

        var email = new PolarInvoiceEmail(
            ownerFirstName,
            organizationName,
            invoice.PlanNameSnapshot,
            invoice.Number,
            CurrencyRules.Format(invoice.Total, invoice.Currency),
            invoice.DueOn,
            _portal.PayLink(invoice.Id),
            companyDetails);

        await _emails.QueueAsync(ownerEmail, ownerName, email, invoice.Id);
    }

    /// <summary>
    /// Charges a renewal on the saved card. No card, a bank check, or a decline sends an email instead.
    /// A successful charge waits for the order.paid webhook.
    /// </summary>
    public async Task ChargeRenewalAsync(BillingInvoice invoice, Organization organization, string ownerEmail, string ownerName, string ownerFirstName, CancellationToken ct = default)
    {
        if (await TryChargeSavedCardAsync(invoice, organization, ownerEmail, ownerName, ownerFirstName, ct))
            return;
        if (string.IsNullOrWhiteSpace(ownerEmail))
            return;
        await QueueInvoiceEmailAsync(invoice, ownerEmail, ownerName, ownerFirstName, organization.Name, ct);
        await _invoices.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Charges the invoice on the organization's saved card. A decline or a bank check emails the owner here, and a
    /// successful charge waits for the order.paid webhook. Returns false when no charge could be tried (no Polar
    /// customer, Polar failing, card charges not enabled): the caller then sends its own pay-link email.
    /// </summary>
    public async Task<bool> TryChargeSavedCardAsync(BillingInvoice invoice, Organization organization, string ownerEmail, string ownerName, string ownerFirstName, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(organization.PolarCustomerId))
            return false;

        PolarChargeResult result;
        try
        {
            result = await _polar.ChargeOffSessionAsync(
                organization.PolarCustomerId, invoice.Total, invoice.Currency.ToString(), invoice.Id, invoice.Number, ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            // The invoice is already saved. A Polar failure must still leave the owner a way to pay.
            _logger.LogWarning(exception, "Polar off-session charge failed for invoice {InvoiceId}.", invoice.Id);
            return false;
        }

        if (result.Succeeded)
            return true;

        if (result.GatewayFlagMissing)
        {
            _logger.LogWarning("Polar off-session charges are not enabled. Invoice {InvoiceId} gets a pay link instead.", invoice.Id);
            return false;
        }

        if (string.IsNullOrWhiteSpace(ownerEmail))
            return true;

        if (result.RequiresAction && !string.IsNullOrWhiteSpace(result.ActionUrl))
            await QueueActionRequiredEmailAsync(invoice, ownerEmail, ownerName, ownerFirstName, organization.Name, result.ActionUrl, ct);
        else if (result.RequiresAction)
            await QueueInvoiceEmailAsync(invoice, ownerEmail, ownerName, ownerFirstName, organization.Name, ct);
        else
            await QueuePaymentFailedEmailAsync(invoice, ownerEmail, ownerName, ownerFirstName, organization.Name, ct);

        await _invoices.SaveChangesAsync(ct);
        return true;
    }

    private async Task QueueActionRequiredEmailAsync(BillingInvoice invoice, string ownerEmail, string ownerName, string ownerFirstName, string organizationName, string actionUrl, CancellationToken ct)
    {
        var email = new PolarActionRequiredEmail(
            ownerFirstName,
            organizationName,
            invoice.PlanNameSnapshot,
            invoice.Number,
            CurrencyRules.Format(invoice.Total, invoice.Currency),
            invoice.DueOn,
            actionUrl,
            await CompanyDetailsAsync(ct));
        await _emails.QueueAsync(ownerEmail, ownerName, email, invoice.Id);
    }

    private async Task QueuePaymentFailedEmailAsync(BillingInvoice invoice, string ownerEmail, string ownerName, string ownerFirstName, string organizationName, CancellationToken ct)
    {
        var email = new PolarPaymentFailedEmail(
            ownerFirstName,
            organizationName,
            invoice.PlanNameSnapshot,
            invoice.Number,
            CurrencyRules.Format(invoice.Total, invoice.Currency),
            invoice.DueOn,
            _portal.PayLink(invoice.Id),
            await CompanyDetailsAsync(ct));
        await _emails.QueueAsync(ownerEmail, ownerName, email, invoice.Id);
    }

    private async Task<WelcomeEmailCompany> CompanyDetailsAsync(CancellationToken ct)
    {
        var company = await _company.GetProfileAsync(ct);
        var address = company?.Address == null ? string.Empty : company.Address.ToText(company.Address.Country?.Name);
        return new WelcomeEmailCompany(company?.Name ?? string.Empty, company?.Email ?? string.Empty, company?.PhoneNumber ?? string.Empty, address);
    }

    /// <summary>
    /// Returns the invoice details the public payment page needs. The invoice must exist and not be terminal
    /// (Expired or Cancelled). No auth — the invoice id (UUID) is the access token.
    /// </summary>
    public async Task<PublicInvoiceDto> GetPublicInvoiceAsync(Guid invoiceId, CancellationToken ct = default)
    {
        var invoice = await _invoices.GetBySpec(new InvoiceSpecification { Id = invoiceId, IgnoreQueryFilters = true })
            ?? throw new NotFoundException("Invoice", invoiceId);

        if (invoice.Status is InvoiceStatus.Expired or InvoiceStatus.Cancelled)
            throw new UserVisibleException("This invoice is no longer payable.", showToast: true);

        var organization = await _organizations.GetBySpec(new OrganizationSpecification { Id = invoice.TenantId, IncludeDetails = true, IgnoreQueryFilters = true })
            ?? throw new NotFoundException("Organization", invoice.TenantId);

        var gateway = await _gateways.GetBySpec(new GatewaySpecification { Id = invoice.BillingGatewayId })
            ?? throw new NotFoundException("Gateway", invoice.BillingGatewayId ?? Guid.Empty);

        if (gateway.IsCash)
            throw new UserVisibleException("This invoice is not payable online.", showToast: true);

        return new PublicInvoiceDto
        {
            InvoiceId = invoice.Id,
            InvoiceNumber = invoice.Number,
            OrganizationName = organization.Name,
            PlanName = invoice.PlanNameSnapshot,
            Amount = invoice.Total,
            Currency = invoice.Currency,
            AmountFormatted = CurrencyRules.Format(invoice.Total, invoice.Currency),
            DueOn = invoice.DueOn,
            Status = invoice.Status,
            IsPaid = invoice.Status == InvoiceStatus.Paid
        };
    }

    /// <summary>
    /// Creates a Polar checkout session for the invoice. Idempotent: finds/creates the Polar customer first.
    /// No auth — called from the public payment page.
    /// </summary>
    public async Task<string> CreateCheckoutSessionAsync(Guid invoiceId, CancellationToken ct = default)
    {
        var invoice = await _invoices.GetBySpec(new InvoiceSpecification { Id = invoiceId, IgnoreQueryFilters = true })
            ?? throw new NotFoundException("Invoice", invoiceId);

        if (invoice.Status is InvoiceStatus.Expired or InvoiceStatus.Cancelled)
            throw new UserVisibleException("This invoice is no longer payable.", showToast: true);
        if (invoice.Status == InvoiceStatus.Paid)
            throw new UserVisibleException("This invoice has already been paid.", showToast: true);

        // Tracked, so the Polar customer found or created below is saved on the organization.
        var organization = await _organizations.GetBySpec(new OrganizationSpecification { Id = invoice.TenantId, IncludeDetails = true, IgnoreQueryFilters = true, AsNoTracking = false })
            ?? throw new NotFoundException("Organization", invoice.TenantId);

        var gateway = await _gateways.GetBySpec(new GatewaySpecification { Id = invoice.BillingGatewayId })
            ?? throw new NotFoundException("Gateway", invoice.BillingGatewayId ?? Guid.Empty);

        if (gateway.IsCash)
            throw new UserVisibleException("This invoice is not payable online.", showToast: true);

        var customerId = await GetOrCreatePolarCustomerIdAsync(organization, ct);
        var successUrl = _portal.PaymentSuccessUrl();
        var session = await _polar.CreateCheckoutAsync(
            customerId,
            invoice.Total,
            invoice.Currency.ToString(),
            invoice.Id,
            invoice.Number,
            successUrl,
            ct);

        return session.Url;
    }

    /// <summary>Resends the Polar invoice email to the organization's owner.</summary>
    public async Task ResendInvoiceEmailAsync(Guid invoiceId, CancellationToken ct = default)
    {
        var invoice = await _invoices.GetBySpec(new InvoiceSpecification { Id = invoiceId })
            ?? throw new NotFoundException("Invoice", invoiceId);

        var gateway = await _gateways.GetBySpec(new GatewaySpecification { Id = invoice.BillingGatewayId });
        if (gateway == null || gateway.IsCash)
            throw new UserVisibleException("This invoice does not have an online payment method.", showToast: true);

        if (invoice.Status is InvoiceStatus.Expired or InvoiceStatus.Cancelled or InvoiceStatus.Paid)
            throw new UserVisibleException("This invoice cannot have its payment email resent.", showToast: true);

        var organization = await _organizations.GetBySpec(new OrganizationSpecification { Id = invoice.TenantId, IncludeDetails = true })
            ?? throw new NotFoundException("Organization", invoice.TenantId);

        var owner = organization.Detail?.OwnerUser;
        if (owner == null)
            throw new UserVisibleException("The organization has no owner to send the email to.", showToast: true);

        await QueueInvoiceEmailAsync(invoice, owner.Email, $"{owner.FirstName} {owner.LastName}".Trim(), owner.FirstName, organization.Name, ct);
        await _invoices.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Saves the Polar customer an order was paid by on the invoice's organization, so its saved card can be
    /// charged next time. A different customer already saved is replaced: the order shows who really pays.
    /// </summary>
    public async Task SaveOrderCustomerAsync(Guid invoiceId, string customerId, CancellationToken ct = default)
    {
        var invoice = await _invoices.GetBySpec(new InvoiceSpecification { Id = invoiceId, IgnoreQueryFilters = true });
        if (invoice == null)
            return;
        var organization = await _organizations.GetBySpec(new OrganizationSpecification { Id = invoice.TenantId, IgnoreQueryFilters = true, AsNoTracking = false });
        if (organization == null || organization.PolarCustomerId == customerId)
            return;

        if (!string.IsNullOrEmpty(organization.PolarCustomerId))
            _logger.LogWarning("Organization {OrganizationId} paid as Polar customer {CustomerId}, not {SavedCustomerId}. The new one is saved.",
                organization.Id, customerId, organization.PolarCustomerId);
        organization.PolarCustomerId = customerId;
        await _invoices.SaveChangesAsync(ct);
    }

    private async Task<string> GetOrCreatePolarCustomerIdAsync(Organization organization, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(organization.PolarCustomerId))
            return organization.PolarCustomerId;

        var ownerEmail = organization.Detail?.OwnerUser?.Email ?? string.Empty;
        var polarCustomer = await _polar.GetOrCreateCustomerAsync(organization.Id, organization.Name, ownerEmail, ct);

        organization.PolarCustomerId = polarCustomer.Id;
        await _invoices.SaveChangesAsync(ct);
        return polarCustomer.Id;
    }
}
