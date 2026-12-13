using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.UnitTests.Billing;

public class OrganizationSlugTests
{
    [Theory]
    [InlineData("Acme Corp", "acme-corp")]
    [InlineData("  Indus Logistics (Pvt) Ltd. ", "indus-logistics-pvt-ltd")]
    [InlineData("Café & Co", "caf-co")]
    [InlineData("مؤسسة", OrganizationSlug.Fallback)]
    [InlineData("---", OrganizationSlug.Fallback)]
    public void FromName_UsesLowerCaseLettersDigitsAndHyphens(string name, string expected)
    {
        Assert.Equal(expected, OrganizationSlug.FromName(name));
    }

    [Fact]
    public void FromName_KeepsTheBaseShort_WithoutATrailingHyphen()
    {
        var slug = OrganizationSlug.FromName(new string('a', 39) + " bcd");

        Assert.Equal(new string('a', 39), slug);
    }

    [Fact]
    public void FirstFree_IsTheSlug_WhenNobodyHasIt()
    {
        Assert.Equal("acme", OrganizationSlug.FirstFree("acme", ["acme-corp"]));
    }

    [Fact]
    public void FirstFree_TakesTheLowestFreeNumber()
    {
        Assert.Equal("acme-2", OrganizationSlug.FirstFree("acme", ["acme"]));
        Assert.Equal("acme-4", OrganizationSlug.FirstFree("acme", ["ACME", "acme-2", "acme-3", "acme-5"]));
    }

    [Fact]
    public void InvoiceNumber_HasTheYearAndSixDigits()
    {
        Assert.Equal("INV-2027-000001", InvoiceNumber.Format(2027, 1));
        Assert.Equal("INV-2026-000438", InvoiceNumber.Format(2026, 438));
    }

    [Theory]
    [InlineData(13500, Currency.PKR, "PKR 13,500")]
    [InlineData(45, Currency.USD, "USD 45.00")]
    [InlineData(600.5, Currency.PKR, "PKR 601")]
    public void CurrencyFormat_UsesTheCodeAndTheCurrencysDecimals(decimal amount, Currency currency, string expected)
    {
        Assert.Equal(expected, CurrencyRules.Format(amount, currency));
    }
}
