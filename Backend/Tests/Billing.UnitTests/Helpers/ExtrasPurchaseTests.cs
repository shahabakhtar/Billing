using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Helpers;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.UnitTests.Helpers;

// An Active subscription on a period of 31 days (27 Dec – 26 Jan), bought on 20 Jan: 7 days are left.
// Users: 10 in the plan, up to 20 extra in packs of 5, PKR 800 a pack a month. Projects: unlimited, no extras.
public class ExtrasPurchaseTests
{
    private static readonly DateTime Now = new(2027, 1, 20, 9, 0, 0, DateTimeKind.Utc);
    private static readonly InvoiceParties Parties = new("Seller", "Seller street", "billing@example.com", "Indus", "Karachi, Pakistan", "owner@example.com");

    private readonly ApplicationFeature _users;
    private readonly ApplicationFeature _projects;
    private readonly TenantSubscription _subscription;

    public ExtrasPurchaseTests()
    {
        var suites = new ProductApplication { Id = Guid.NewGuid(), Name = "Suites" };
        _users = new ApplicationFeature { Id = Guid.NewGuid(), ApplicationId = suites.Id, Code = "users", Name = "Users", Kind = FeatureKind.Quota, UnitLabel = "users" };
        _projects = new ApplicationFeature { Id = Guid.NewGuid(), ApplicationId = suites.Id, Code = "projects", Name = "Projects", Kind = FeatureKind.Quota, UnitLabel = "projects", SortOrder = 1 };
        suites.Features = [_users, _projects];

        var plan = new BillingPlan { Id = Guid.NewGuid(), Name = "Business", Interval = BillingInterval.Monthly };
        var version = new BillingPlanVersion { Id = Guid.NewGuid(), Plan = plan, VersionNumber = 3 };
        var usersInPlan = new BillingPlanFeature
        {
            Id = Guid.NewGuid(), ApplicationId = suites.Id, ApplicationFeatureId = _users.Id, IsEnabled = true,
            Quantity = 10, MaxAdditionalQuantity = 20, AdditionalQuantityStep = 5
        };
        version.Applications =
        [
            new BillingPlanApplication
            {
                Id = Guid.NewGuid(), ApplicationId = suites.Id, Application = suites,
                Features = [usersInPlan, new BillingPlanFeature { Id = Guid.NewGuid(), ApplicationId = suites.Id, ApplicationFeatureId = _projects.Id, IsEnabled = true, IsUnlimited = true }]
            }
        ];
        var price = new BillingPlanPrice
        {
            Id = Guid.NewGuid(), BillingRegionId = Guid.NewGuid(), Region = new BillingRegion { Code = "PAKISTAN" },
            BillingGatewayId = Guid.NewGuid(), Currency = Currency.PKR, Amount = 9_500,
            FeatureExtras = [new BillingPlanPriceFeatureExtra { BillingPlanFeatureId = usersInPlan.Id, ExtraPackAmount = 800 }]
        };

        _subscription = FirstSubscription.Build(Guid.NewGuid(), "PK", plan, version, price, [suites], [], Parties, Now.AddDays(-30)).Subscription;
        // Loaded from the database, the copy has its names; the builder above leaves them out so they aren't inserted again.
        _subscription.BillingPlanVersion = version;
        foreach (var planApplication in _subscription.PlanApplications)
        {
            planApplication.Application = suites;
            foreach (var feature in planApplication.Features)
                feature.ApplicationFeature = suites.Features.Single(item => item.Id == feature.ApplicationFeatureId);
        }
        _subscription.PlanPrice!.Region = price.Region;
        _subscription.Status = SubscriptionStatus.Active;
        _subscription.CurrentPeriodStart = new DateOnly(2026, 12, 27);
        _subscription.CurrentPeriodEnd = new DateOnly(2027, 1, 27);
    }

    [Fact]
    public void EachPack_IsPricedForTheDaysLeft_AndRoundedToTheCurrency()
    {
        var invoice = Buy(10).Invoice;

        var line = Assert.Single(invoice.Lines);
        Assert.Equal(InvoiceLineType.ExtraUnits, line.LineType);
        Assert.Equal("Suites, extra users, 2 packs of 5, 7 of 31 days", line.Description);
        // 800 × 7 / 31 = 180.65 a pack, and the rupee has no decimals.
        Assert.Equal((2, 181m, 362m), (line.Quantity, line.UnitAmount, line.LineTotal));
        Assert.Equal(362m, invoice.Total);
    }

    [Fact]
    public void TheInvoice_IsAnOpenExtrasInvoice_PayableUntilTheNextDay()
    {
        var invoice = Buy(5).Invoice;

        Assert.Equal((InvoiceKind.Extras, InvoiceStatus.Open), (invoice.Kind, invoice.Status));
        Assert.Equal(new DateOnly(2027, 1, 21), invoice.DueOn);
        Assert.Equal(invoice.DueOn, invoice.OriginalDueOn);
        Assert.Equal((new DateOnly(2027, 1, 20), new DateOnly(2027, 1, 27)), (invoice.PeriodStart, invoice.PeriodEnd));
        Assert.Equal(_subscription.Id, invoice.TenantSubscriptionId);
        Assert.Equal(_subscription.PlanPrice!.BillingGatewayId, invoice.BillingGatewayId);
        Assert.Equal(("Business", 3, "PAKISTAN", Currency.PKR), (invoice.PlanNameSnapshot, invoice.VersionNumberSnapshot, invoice.RegionCodeSnapshot, invoice.Currency));
        Assert.Equal("owner@example.com", invoice.PayerEmail);
    }

    [Fact]
    public void TheExtras_WaitForPayment_AndRememberWhatTheyWerePricedFor()
    {
        var result = Buy(5);

        var extra = Assert.Single(result.Extras);
        Assert.Equal(FeatureAdjustmentStatus.PendingPayment, extra.Status);
        Assert.Equal((_users.Id, 5, 800m), (extra.ApplicationFeatureId, extra.Quantity, extra.UnitPriceSnapshot));
        Assert.Equal((800m, 181m), (extra.FullPeriodAmount, extra.ChargedAmount));
        Assert.Equal((31, 7), (extra.PeriodDays, extra.RemainingDays));
        Assert.Equal(new DateTime(2027, 1, 27, 0, 0, 0, DateTimeKind.Utc), extra.EffectiveTo);
        Assert.Equal(result.Invoice.Id, extra.BillingInvoiceId);
        Assert.Equal(extra.Id, Assert.Single(result.Invoice.Lines).TenantFeatureAdjustmentId);
    }

    [Theory]
    [InlineData(3, "packs of 5")]
    [InlineData(0, "how many")]
    [InlineData(25, "at most 20 more")]
    public void Quantities_ThePlanDoesNotSell_AreRefused(int quantity, string message)
    {
        var error = Assert.Throws<UserVisibleException>(() => Buy(quantity));

        Assert.Contains(message, error.Message);
        Assert.Equal("Extras", error.Key);
    }

    [Fact]
    public void ExtrasHeldOrWaitingForPayment_CountTowardsTheMaximum()
    {
        Hold(10, FeatureAdjustmentStatus.Active);
        Hold(5, FeatureAdjustmentStatus.PendingPayment);
        Hold(5, FeatureAdjustmentStatus.Cancelled);

        var error = Assert.Throws<UserVisibleException>(() => Buy(10));

        Assert.Contains("at most 5 more", error.Message);
        Assert.Single(Buy(5).Invoice.Lines);
    }

    [Fact]
    public void AFeatureWithoutAnExtraPrice_IsRefused()
        => Assert.Throws<UserVisibleException>(() => ExtrasPurchase.Build(_subscription, [new OrganizationExtraRequest { ApplicationFeatureId = _projects.Id, Quantity = 5 }], Parties, Now));

    [Fact]
    public void NothingChosen_IsRefused()
        => Assert.Contains("at least one pack", Assert.Throws<UserVisibleException>(() => ExtrasPurchase.Build(_subscription, [], Parties, Now)).Message);

    [Fact]
    public void BoughtOnThePeriodsLastDay_IsPayableThatDayOnly_SoItIsPaidBeforeTheRenewal()
    {
        var invoice = ExtrasPurchase.Build(_subscription, Users(5), Parties, new DateTime(2027, 1, 26, 9, 0, 0, DateTimeKind.Utc)).Invoice;

        Assert.Equal(new DateOnly(2027, 1, 26), invoice.DueOn);
        Assert.Equal("Suites, extra users, 1 pack of 5, 1 of 31 days", Assert.Single(invoice.Lines).Description);
    }

    [Fact]
    public void WithNoDaysLeftInThePeriod_NothingCanBeBought()
    {
        var error = Assert.Throws<UserVisibleException>(() => ExtrasPurchase.Build(_subscription, Users(5), Parties, new DateTime(2027, 1, 27, 9, 0, 0, DateTimeKind.Utc)));

        Assert.Equal(ExtrasPurchase.NoDaysLeftMessage, error.Message);
    }

    private ExtrasPurchase.Result Buy(int users) => ExtrasPurchase.Build(_subscription, Users(users), Parties, Now);

    private List<OrganizationExtraRequest> Users(int quantity) => [new OrganizationExtraRequest { ApplicationFeatureId = _users.Id, Quantity = quantity }];

    private void Hold(int quantity, FeatureAdjustmentStatus status) => _subscription.FeatureAdjustments.Add(new TenantFeatureAdjustment
    {
        Id = Guid.NewGuid(), TenantId = _subscription.TenantId, TenantSubscriptionId = _subscription.Id,
        ApplicationFeatureId = _users.Id, Quantity = quantity, Status = status
    });
}
