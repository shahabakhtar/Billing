using Billing.Application.Emails;
using Billing.Infrastructure.Emails;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Billing.UnitTests.Emails;

public class PaymentReceivedEmailTests
{
    private static readonly EmailTemplateRenderer Renderer =
        new(new ServiceCollection().BuildServiceProvider(), NullLoggerFactory.Instance);

    private static PaymentReceivedEmail Email(string? reference, bool trialEnded, string? extrasNote) => new(
        "Ayesha",
        "Indus Logistics",
        "Business",
        "INV-2026-000438",
        "PKR 13,500",
        new DateOnly(2026, 12, 14),
        reference,
        new DateOnly(2026, 12, 14),
        new DateOnly(2027, 1, 13),
        trialEnded,
        extrasNote,
        new WelcomeEmailCompany("Example Ltd", "billing@example.com", "", ""));

    [Fact]
    public async Task SaysWhatWasPaid_TheCurrentPeriod_AndThatTheTrialEnded()
    {
        var email = await Renderer.RenderAsync(Email("TRX-204471", trialEnded: true, "The 5 extra Suites users can now be used."));

        Assert.Equal("Payment received for INV-2026-000438", email.Subject);
        Assert.Contains("Hi Ayesha,", email.Html);
        Assert.Contains("PKR 13,500", email.Html);
        Assert.Contains("TRX-204471", email.Html);
        Assert.Contains("14 Dec 2026 – 13 Jan 2027", email.Html);
        Assert.Contains("Your trial ended when you paid. The 5 extra Suites users can now be used.", email.Html);
        Assert.Contains("Your paid invoice INV-2026-000438.pdf is attached.", email.Html);
        Assert.Contains("Contact us at billing@example.com.", email.Html);
    }

    [Fact]
    public async Task LeavesOutWhatThereIsNot()
    {
        var email = await Renderer.RenderAsync(Email(null, trialEnded: false, null));

        Assert.DoesNotContain("Reference number", email.Html);
        Assert.DoesNotContain("trial", email.Html);
        Assert.DoesNotContain("can now be used", email.Html);
    }
}
