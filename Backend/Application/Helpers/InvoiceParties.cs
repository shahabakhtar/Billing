using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Helpers;

/// <summary>Seller and payer as they are copied onto an invoice at issue.</summary>
public sealed record InvoiceParties(
    string SellerName, string SellerAddress, string SellerEmail,
    string PayerName, string PayerAddress, string PayerEmail)
{
    /// <param name="organization">With its detail and address loaded.</param>
    /// <param name="countryName">Used for the payer address, which falls back to just the country when there is none.</param>
    public static InvoiceParties For(CompanyProfile? company, Organization organization, string? countryName, string payerEmail)
    {
        var detail = organization.Detail!;
        return new InvoiceParties(
            company?.Name ?? string.Empty,
            company?.Address?.ToText(company.Address.Country?.Name) ?? string.Empty,
            company?.Email ?? string.Empty,
            detail.LegalName.Length > 0 ? detail.LegalName : organization.Name,
            detail.Address?.ToText(countryName) ?? countryName ?? string.Empty,
            payerEmail);
    }
}
