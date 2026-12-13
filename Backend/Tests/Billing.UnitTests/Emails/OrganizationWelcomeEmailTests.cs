using System.Text;
using Billing.Application.Emails;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Emails;
using Billing.Infrastructure.Invoices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Billing.UnitTests.Emails;

public class OrganizationWelcomeEmailTests
{
    private static readonly EmailTemplateRenderer Renderer =
        new(new ServiceCollection().BuildServiceProvider(), NullLoggerFactory.Instance);

    private static readonly DateOnly Today = new(2026, 12, 13);

    private static OrganizationWelcomeEmail Welcome(DateOnly? trialEndsOn, bool paid = false, string companyEmail = "billing@example.com") => new(
        "Ayesha",
        "Indus Logistics",
        "Business",
        "Monthly",
        "Pakistan",
        [new WelcomeEmailApplication("Suites", "10 users (+5 on order), 20 projects, unlimited boards"), new WelcomeEmailApplication("TimeLinks", "10 users")],
        "The 5 extra Suites users are on your first invoice. They can be used once it's paid.",
        trialEndsOn,
        "INV-2026-000438",
        paid ? "PKR 0" : "PKR 13,500",
        paid,
        trialEndsOn ?? Today,
        new DateOnly(2027, 1, 26),
        Today,
        new WelcomeEmailCompany("Example Ltd", companyEmail, "", "1 Main Road, Karachi, Pakistan"));

    [Fact]
    public async Task WithATrial_SaysWhenItEnds_AndHowToPay()
    {
        var email = await Renderer.RenderAsync(Welcome(new DateOnly(2026, 12, 27)));

        Assert.Equal("Welcome to Business, Indus Logistics", email.Subject);
        Assert.Contains("Hi Ayesha,", email.Html);
        Assert.Contains("your free trial has started. It ends on 27 Dec 2026.", email.Html);
        Assert.Contains("10 users (&#x2B;5 on order), 20 projects, unlimited boards", email.Html);
        Assert.Contains("They can be used once it&#x27;s paid.", email.Html);
        Assert.Contains("INV-2026-000438", email.Html);
        Assert.Contains("PKR 13,500", email.Html);
        Assert.Contains("27 Dec 2026, when your trial ends", email.Html);
        Assert.Contains("Contact us at billing@example.com to arrange it.", email.Html);
        Assert.Contains("Example Ltd &#xB7; 1 Main Road, Karachi, Pakistan", email.Html);
        Assert.DoesNotContain("href=", email.Html);
    }

    [Fact]
    public async Task WithoutATrial_IsDueToday()
    {
        var email = await Renderer.RenderAsync(Welcome(null));

        Assert.Contains("Your subscription starts as soon as your first invoice is paid.", email.Html);
        Assert.Contains("Today, 13 Dec 2026", email.Html);
        Assert.DoesNotContain("trial", email.Html);
    }

    [Fact]
    public async Task Paid_SaysThereIsNothingToPay()
    {
        var email = await Renderer.RenderAsync(Welcome(null, paid: true));

        Assert.Contains("your subscription is active", email.Html);
        Assert.Contains("Paid, nothing to pay", email.Html);
        Assert.DoesNotContain("How to pay", email.Html);
    }

    [Fact]
    public async Task WithoutACompanyEmail_StillSaysToContactUs()
    {
        var email = await Renderer.RenderAsync(Welcome(null, companyEmail: ""));

        Assert.Contains("Contact us to arrange it.", email.Html);
    }

    [Fact]
    public void InvoicePdf_IsAPdf()
    {
        var invoice = new BillingInvoice
        {
            Number = "INV-2026-000438",
            Kind = InvoiceKind.First,
            Status = InvoiceStatus.Open,
            Currency = Currency.PKR,
            Total = 13_500,
            PlanNameSnapshot = "Business",
            RegionCodeSnapshot = "PAKISTAN",
            IntervalSnapshot = BillingInterval.Monthly,
            SellerName = "Example Ltd",
            SellerEmail = "billing@example.com",
            PayerName = "Indus Logistics",
            PayerEmail = "ayesha@example.com",
            IssuedAt = new DateTime(2026, 12, 13, 9, 0, 0, DateTimeKind.Utc),
            DueOn = new DateOnly(2026, 12, 27),
            OriginalDueOn = new DateOnly(2026, 12, 27),
            PeriodStart = new DateOnly(2026, 12, 27),
            PeriodEnd = new DateOnly(2027, 1, 27),
            Lines =
            [
                new BillingInvoiceLine { Description = "Business plan, 1 month", Quantity = 1, UnitAmount = 9_500, LineTotal = 9_500, SortOrder = 0,
                    PeriodStart = new DateOnly(2026, 12, 27), PeriodEnd = new DateOnly(2027, 1, 27) },
                new BillingInvoiceLine { Description = "Suites, extra users", Quantity = 5, UnitAmount = 800, LineTotal = 4_000, SortOrder = 1 }
            ]
        };

        var pdf = InvoicePdfRenderer.Render(invoice, ["Suites", "TimeLinks"], new DateTime(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 13, 9, 0, 0, DateTimeKind.Utc));

        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        Assert.True(pdf.Length > 1000);
    }
}
