namespace Billing.Core.Domain.Entities;

public static class AddressExtensions
{
    /// <summary>One line for invoices and emails: street lines, then "city state postcode", then the country; empty parts are left out.</summary>
    public static string ToText(this Address address, string? countryName)
    {
        var cityLine = string.Join(" ", new[] { address.City, address.State, address.PostalCode }.Where(value => !string.IsNullOrWhiteSpace(value)));
        return string.Join(", ", new[] { address.Line1, address.Line2, cityLine, countryName }.Where(value => !string.IsNullOrWhiteSpace(value)));
    }
}
