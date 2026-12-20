using Billing.Application.Emails;
using Billing.Infrastructure.Emails;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Billing.UnitTests.Emails;

public class PlanChangeEmailTests
{
    private const string PayLink = "https://portal.example.com/pay/1";

    private static readonly EmailTemplateRenderer Renderer =
        new(new ServiceCollection().BuildServiceProvider(), NullLoggerFactory.Instance);

    private static PlanChangeDetails Details(bool paid = false, string? credit = "PKR 300") => new(
        "Ayesha", "Indus Logistics", "Business", "INV-2026-000014", paid ? "PKR 0" : "PKR 1,200", credit, paid,
        new DateOnly(2026, 12, 20), new DateOnly(2027, 1, 19), new DateOnly(2026, 12, 27),
        new WelcomeEmailCompany("Example Ltd", "billing@example.com", "", "1 Main Road, Karachi"));

    [Fact]
    public async Task NothingToPay_ShowsThePeriod_AndNoPaymentSteps()
    {
        var email = await Renderer.RenderAsync(new PlanChangedEmail(Details(paid: true)));

        Assert.Equal("Your plan for Indus Logistics has changed", email.Subject);
        Assert.Contains("19 Jan 2027", email.Html);
        Assert.DoesNotContain("Please pay by", email.Html);
    }

    [Fact]
    public async Task PaidOnline_HasThePayButton_AndNoCashSteps()
    {
        var email = await Renderer.RenderAsync(new PlanChangedPayOnlineEmail(Details(), PayLink));

        Assert.Contains($"href=\"{PayLink}\"", email.Html);
        Assert.Contains("Please pay by 27 Dec 2026", email.Html);
        Assert.DoesNotContain("bank transfer", email.Html);
    }

    [Fact]
    public async Task PaidByCash_SaysWhoToContact_WithoutAButton()
    {
        var email = await Renderer.RenderAsync(new PlanChangedPayCashEmail(Details(credit: null)));

        Assert.Contains("Contact us at billing@example.com for payment details.", email.Html);
        Assert.DoesNotContain("Pay now", email.Html);
        Assert.DoesNotContain("Discount for unused days", email.Html);
    }

    [Theory]
    [InlineData(false, PayLink, "Pay now")]
    [InlineData(false, null, "bank transfer")]
    [InlineData(true, null, "Current period")]
    public async Task Restarted_FollowsHowItIsPaid(bool paid, string? payLink, string expected)
    {
        var email = await Renderer.RenderAsync(new SubscriptionRestartedEmail(Details(paid, credit: null), payLink));

        Assert.Equal("Your subscription for Indus Logistics has restarted", email.Subject);
        Assert.Contains(expected, email.Html);
        Assert.Equal(!paid, email.Html.Contains("Please pay by"));
    }
}
