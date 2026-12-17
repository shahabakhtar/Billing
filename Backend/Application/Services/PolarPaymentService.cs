using Billing.Application.Abstractions;
using Billing.Application.Config;
using Billing.Core.Domain.Entities;
using Billing.Application.DTO.Invoices;
using Billing.Application.Emails;
using Billing.Application.Exceptions;
using Billing.Application.Specifications;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;
using Microsoft.Extensions.Options;

namespace Billing.Application.Services;

public sealed class PolarPaymentService
{
    private readonly IInvoiceRepository _invoices;
    private readonly IOrganizationRepository _organizations;
    private readonly IGatewayRepository _gateways;
    private readonly IOrganizationGatewayCustomerRepository _gatewayCustomers;
    private readonly IPolarClient _polar;
    private readonly IEmailService _emails;
    private readonly AdminPortalConfig _portal;
    private readonly ICompanyProfileRepository _company;

    public PolarPaymentService(
        IInvoiceRepository invoices,
        IOrganizationRepository organizations,
        IGatewayRepository gateways,
        IOrganizationGatewayCustomerRepository gatewayCustomers,
        IPolarClient polar,
        IEmailService emails,
        IOptions<AdminPortalConfig> portal,
        ICompanyProfileRepository company)
    {
        _invoices = invoices;
        _organizations = organizations;
        _gateways = gateways;
        _gatewayCustomers = gatewayCustomers;
        _polar = polar;
        _emails = emails;
        _portal = portal.Value;
        _company = company;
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

        var organization = await _organizations.GetBySpec(new OrganizationSpecification { Id = invoice.TenantId, IncludeDetails = true, IgnoreQueryFilters = true })
            ?? throw new NotFoundException("Organization", invoice.TenantId);

        var gateway = await _gateways.GetBySpec(new GatewaySpecification { Id = invoice.BillingGatewayId })
            ?? throw new NotFoundException("Gateway", invoice.BillingGatewayId ?? Guid.Empty);

        if (gateway.IsCash)
            throw new UserVisibleException("This invoice is not payable online.", showToast: true);

        var polarCustomer = await GetOrCreatePolarCustomerAsync(organization, gateway.Id, ct);
        var successUrl = _portal.PaymentSuccessUrl();
        var session = await _polar.CreateCheckoutAsync(
            polarCustomer.ExternalCustomerId,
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

    private async Task<OrganizationGatewayCustomer> GetOrCreatePolarCustomerAsync(Organization organization, Guid gatewayId, CancellationToken ct)
    {
        var existing = await _gatewayCustomers.GetByOrganizationAndGatewayAsync(organization.Id, gatewayId, ct);
        if (existing != null)
            return existing;

        var owner = organization.Detail?.OwnerUser;
        var ownerEmail = owner?.Email ?? string.Empty;
        var polarCustomer = await _polar.GetOrCreateCustomerAsync(organization.Id, organization.Name, ownerEmail, ct);

        var row = new OrganizationGatewayCustomer
        {
            Id = Guid.NewGuid(),
            OrganizationId = organization.Id,
            BillingGatewayId = gatewayId,
            ExternalCustomerId = polarCustomer.Id,
            CreatedAt = DateTime.UtcNow
        };
        await _gatewayCustomers.SaveAsync(row, ct);
        return row;
    }
}
