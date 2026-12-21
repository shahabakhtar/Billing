using Billing.Application.Emails;
using Billing.Infrastructure.Emails;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Billing.UnitTests.Emails;

public class ExtrasInvoiceEmailTests
{
    private const string PayLink = "https://portal.example.com/pay/1";

    private static readonly EmailTemplateRenderer Renderer =
        new(new ServiceCollection().BuildServiceProvider(), NullLoggerFactory.Instance);

    private static ExtrasInvoiceEmail Email(string? payLink) => new(
        "Ayesha", "Indus Logistics", "INV-2027-000014", "PKR 905", "5 extra Suites users",
        new DateOnly(2027, 1, 21), new DateOnly(2027, 1, 26), payLink,
        new WelcomeEmailCompany("Example Ltd", "billing@example.com", "", "1 Main Road, Karachi"));

    [Fact]
    public async Task SaysWhatIsBought_UntilWhen_AndThatNothingIsAddedUnpaid()
    {
        var email = await Renderer.RenderAsync(Email(payLink: null));

        Assert.Equal("Your invoice for extras on Indus Logistics", email.Subject);
        Assert.Contains("5 extra Suites users", email.Html);
        Assert.Contains("PKR 905", email.Html);
        Assert.Contains("26 Jan 2027", email.Html);
        Assert.Contains("Please pay by 21 Jan 2027", email.Html);
        Assert.Contains("nothing is added", email.Html);
    }

    [Fact]
    public async Task PaidByCash_SaysWhoToContact_WithoutAButton()
    {
        var email = await Renderer.RenderAsync(Email(payLink: null));

        Assert.Contains("Contact us at billing@example.com for payment details.", email.Html);
        Assert.DoesNotContain("Pay now", email.Html);
    }

    [Fact]
    public async Task PaidOnline_HasThePayButton_AndNoCashSteps()
    {
        var email = await Renderer.RenderAsync(Email(PayLink));

        Assert.Contains($"href=\"{PayLink}\"", email.Html);
        Assert.DoesNotContain("bank transfer", email.Html);
    }
}
