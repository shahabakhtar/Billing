using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Helpers;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.UnitTests.Helpers;

public class FirstSubscriptionTests
{
    private static readonly DateTime Now = new(2026, 12, 13, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Guid OrganizationId = Guid.NewGuid();
    private static readonly InvoiceParties Parties = new("Seller", "Seller street", "billing@example.com", "Indus", "Karachi, Pakistan", "owner@example.com");

    private readonly ApplicationFeature _users;
    private readonly ApplicationFeature _projects;
    private readonly ApplicationFeature _boards;
    private readonly ProductApplication _suites;
    private readonly BillingPlan _plan;
    private readonly BillingPlanVersion _version;
    private readonly BillingPlanPrice _price;

    public FirstSubscriptionTests()
    {
        _suites = new ProductApplication { Id = Guid.NewGuid(), Name = "Suites" };
        _users = Feature("users", "Users", FeatureKind.Quota, "users", 0);
        _projects = Feature("projects", "Projects", FeatureKind.Quota, "projects", 1);
        _boards = Feature("boards", "Boards", FeatureKind.Boolean, "", 2);
        _suites.Features = [_users, _projects, _boards];

        _plan = new BillingPlan { Id = Guid.NewGuid(), Name = "Business", Interval = BillingInterval.Monthly };
        _version = new BillingPlanVersion { Id = Guid.NewGuid(), Plan = _plan, VersionNumber = 1, TrialDays = 14, SeatBillingModel = SeatBillingModel.PerSeat };
        var planApplication = new BillingPlanApplication { Id = Guid.NewGuid(), ApplicationId = _suites.Id, Application = _suites };
        var usersInPlan = new BillingPlanFeature
        {
            Id = Guid.NewGuid(), ApplicationId = _suites.Id, ApplicationFeatureId = _users.Id, IsEnabled = true,
            Quantity = 10, MaxAdditionalQuantity = 20, AdditionalQuantityStep = 5
        };
        planApplication.Features =
        [
            usersInPlan,
            new BillingPlanFeature { Id = Guid.NewGuid(), ApplicationId = _suites.Id, ApplicationFeatureId = _projects.Id, IsEnabled = true, IsUnlimited = true }
        ];
        _version.Applications = [planApplication];
        _price = new BillingPlanPrice
        {
            Id = Guid.NewGuid(), BillingRegionId = Guid.NewGuid(), Region = new BillingRegion { Code = "PAKISTAN" },
            BillingGatewayId = Guid.NewGuid(), Currency = Currency.PKR, Amount = 9_500,
            FeatureExtras = [new BillingPlanPriceFeatureExtra { BillingPlanFeatureId = usersInPlan.Id, ExtraPackAmount = 800 }]
        };
    }

    private ApplicationFeature Feature(string code, string name, FeatureKind kind, string unit, int sort)
        => new() { Id = Guid.NewGuid(), ApplicationId = Guid.Empty, Code = code, Name = name, Kind = kind, UnitLabel = unit, SortOrder = sort };

    private FirstSubscription.Result Build(params OrganizationExtraRequest[] extras)
        => FirstSubscription.Build(OrganizationId, "PK", _plan, _version, _price, [_suites], extras, Parties, Now);

    [Fact]
    public void CopiesEveryFeature_AndSwitchesOffThoseThePlanLeavesOut()
    {
        var subscription = Build().Subscription;

        var features = subscription.PlanApplications.Single().Features;
        Assert.Equal(3, features.Count);
        var users = features.Single(feature => feature.ApplicationFeatureId == _users.Id);
        Assert.True(users.IsEnabled);
        Assert.Equal(10, users.Quantity);
        Assert.Equal(SeatBillingModel.PerSeat, users.SeatBillingModel);
        Assert.True(features.Single(feature => feature.ApplicationFeatureId == _projects.Id).IsUnlimited);
        var boards = features.Single(feature => feature.ApplicationFeatureId == _boards.Id);
        Assert.False(boards.IsEnabled);
        Assert.Null(boards.SeatBillingModel);
        Assert.All(features, feature => Assert.Equal(OrganizationId, feature.TenantId));
        Assert.Null(subscription.PlanApplications.Single().Application);
    }

    [Fact]
    public void CopiesThePrice_WithAnExtraRowOnlyForFeaturesThatSellExtras()
    {
        var price = Build().Subscription.PlanPrice!;

        Assert.Equal(9_500, price.Amount);
        Assert.Equal(Currency.PKR, price.Currency);
        Assert.Equal(BillingInterval.Monthly, price.Interval);
        var extra = Assert.Single(price.FeatureExtras);
        Assert.Equal(800, extra.ExtraPackAmount);
        Assert.Equal(_users.Id, extra.Feature.ApplicationFeatureId);
    }

    [Fact]
    public void WithATrial_IsTrialing_AndTheInvoiceIsDueWhenItEnds()
    {
        var result = Build();

        Assert.Equal(SubscriptionStatus.Trialing, result.Subscription.Status);
        Assert.Equal(new DateTime(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc), result.Subscription.TrialEndsAt);
        Assert.True(result.Subscription.IsCurrent);
        Assert.Equal(InvoiceKind.First, result.Invoice.Kind);
        Assert.Equal(InvoiceStatus.Open, result.Invoice.Status);
        Assert.Equal(new DateOnly(2026, 12, 27), result.Invoice.DueOn);
        Assert.Equal(result.Invoice.DueOn, result.Invoice.OriginalDueOn);
        Assert.Equal(9_500, result.Invoice.Total);
        Assert.Equal("Business plan, 1 month", Assert.Single(result.Invoice.Lines).Description);
        Assert.Equal("owner@example.com", result.Invoice.PayerEmail);
        Assert.Equal("PAKISTAN", result.Invoice.RegionCodeSnapshot);
    }

    [Fact]
    public void Extras_AreBilledOnTheFirstInvoice_PerPack_AndWaitForPayment()
    {
        var result = Build(new OrganizationExtraRequest { ApplicationFeatureId = _users.Id, Quantity = 10 });

        // Users come in packs of 5 at 800 a pack: 10 users are 2 packs.
        Assert.Equal(11_100, result.Invoice.Total);
        var line = result.Invoice.Lines.Single(item => item.LineType == InvoiceLineType.ExtraUnits);
        Assert.Equal("Suites, extra users, 2 packs of 5", line.Description);
        Assert.Equal((2, 800m, 1_600m), (line.Quantity, line.UnitAmount, line.LineTotal));
        Assert.Equal(10, Assert.Single(result.Subscription.FeatureAdjustments).Quantity);
        var adjustment = Assert.Single(result.Subscription.FeatureAdjustments);
        Assert.Equal(FeatureAdjustmentStatus.PendingPayment, adjustment.Status);
        Assert.Equal(adjustment.Id, line.TenantFeatureAdjustmentId);
        Assert.Equal(result.Invoice.Id, adjustment.BillingInvoiceId);
    }

    [Theory]
    [InlineData(3, "packs of 5")]
    [InlineData(25, "at most 20")]
    [InlineData(0, "how many")]
    public void Extras_OutsideThePlansLimits_AreRefused(int quantity, string message)
    {
        var error = Assert.Throws<UserVisibleException>(() => Build(new OrganizationExtraRequest { ApplicationFeatureId = _users.Id, Quantity = quantity }));

        Assert.Contains(message, error.Message);
        Assert.Equal("Extras", error.Key);
    }

    [Fact]
    public void Extras_ForAFeatureWithoutAnExtraPrice_AreRefused()
    {
        Assert.Throws<UserVisibleException>(() => Build(new OrganizationExtraRequest { ApplicationFeatureId = _projects.Id, Quantity = 5 }));
    }

    [Fact]
    public void AFreePlan_IsPaidAtOnce_AndActive()
    {
        _price.Amount = 0;
        _price.FeatureExtras = [];

        var result = Build();

        Assert.Equal(SubscriptionStatus.Active, result.Subscription.Status);
        Assert.Null(result.Subscription.TrialEndsAt);
        Assert.Equal(InvoiceStatus.Paid, result.Invoice.Status);
        Assert.Equal(Now, result.Invoice.PaidAt);
        Assert.Equal(0, result.Invoice.Total);
    }

    [Fact]
    public void WithTrialDaysOnThePlan_ButAllowTrialFalse_IsPendingDueInSevenDays_NotTrialing()
    {
        var result = FirstSubscription.Build(OrganizationId, "PK", _plan, _version, _price, [_suites], [], Parties, Now, allowTrial: false);

        Assert.Equal(SubscriptionStatus.Pending, result.Subscription.Status);
        Assert.Null(result.Subscription.TrialEndsAt);
        Assert.Equal(DateOnly.FromDateTime(Now).AddDays(7), result.Invoice.DueOn);
    }

    [Fact]
    public void IsCurrentFalse_BuildsAWaitingSubscription()
    {
        var result = FirstSubscription.Build(OrganizationId, "PK", _plan, _version, _price, [_suites], [], Parties, Now, isCurrent: false);

        Assert.False(result.Subscription.IsCurrent);
    }

    [Fact]
    public void KindPlanChange_SetsTheInvoicesKind()
    {
        var result = FirstSubscription.Build(OrganizationId, "PK", _plan, _version, _price, [_suites], [], Parties, Now, kind: InvoiceKind.PlanChange);

        Assert.Equal(InvoiceKind.PlanChange, result.Invoice.Kind);
    }
}
