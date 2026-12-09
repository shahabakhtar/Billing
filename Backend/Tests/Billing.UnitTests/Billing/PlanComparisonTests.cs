using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.UnitTests.Billing;

public class PlanComparisonTests
{
    private static readonly Guid Suites = Applications.SuitesId;
    private static readonly Guid TimeLinks = Applications.TimeLinksId;
    private static readonly Guid Users = ApplicationFeatures.SuitesUsersId;
    private static readonly Guid Projects = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Export = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static PlanFeatureTerms UsersTerms => new(Users, true, false, 20, 10, 5, 300m);
    private static PlanFeatureTerms ProjectsTerms => new(Projects, true, false, 50, 0, 1, null);
    private static PlanFeatureTerms ExportTerms => new(Export, true, false, null, 0, 1, null);

    private static PlanTerms Terms(
        decimal amount = 5000m,
        Currency currency = Currency.PKR,
        BillingInterval interval = BillingInterval.Monthly,
        params PlanApplicationTerms[] applications) =>
        new(amount, currency, interval, applications.Length > 0 ? applications : [SuitesTerms()]);

    private static PlanApplicationTerms SuitesTerms(params PlanFeatureTerms[] features) =>
        new(Suites, features.Length > 0 ? features : [UsersTerms, ProjectsTerms, ExportTerms]);

    [Fact]
    public void IdenticalTerms_HaveNoDifferences()
    {
        Assert.Empty(PlanComparison.Compare(Terms(), Terms()));
    }

    [Theory]
    [InlineData(6000, PlanDifferenceEffect.Worse)]
    [InlineData(4000, PlanDifferenceEffect.Better)]
    public void APriceChange_IsWorseWhenItGoesUp(decimal amount, PlanDifferenceEffect effect)
    {
        var difference = Assert.Single(PlanComparison.Compare(Terms(), Terms(amount)));

        Assert.Equal(new PlanDifference(PlanDifferenceType.Price, effect, null, null, "5000", amount.ToString()), difference);
    }

    [Fact]
    public void ACurrencyChange_IsReportedWithANeutralPrice()
    {
        var differences = PlanComparison.Compare(Terms(), Terms(20m, Currency.AED));

        Assert.Equal(
            [
                new PlanDifference(PlanDifferenceType.Currency, PlanDifferenceEffect.Neutral, null, null, "PKR", "AED"),
                new PlanDifference(PlanDifferenceType.Price, PlanDifferenceEffect.Neutral, null, null, "5000", "20"),
                new PlanDifference(PlanDifferenceType.ExtraUnitAmount, PlanDifferenceEffect.Neutral, Suites, Users, "300", "300")
            ],
            differences);
    }

    [Fact]
    public void AnIntervalChange_IsNeutral()
    {
        var difference = Assert.Single(PlanComparison.Compare(Terms(), Terms(interval: BillingInterval.Yearly)));

        Assert.Equal(new PlanDifference(PlanDifferenceType.Interval, PlanDifferenceEffect.Neutral, null, null, "Monthly", "Yearly"), difference);
    }

    [Fact]
    public void AnAddedApplication_IsBetter_AndARemovedOne_IsWorse_WithoutListingItsFeatures()
    {
        var timeLinks = new PlanApplicationTerms(TimeLinks, [new PlanFeatureTerms(ApplicationFeatures.TimeLinksUsersId, true, false, 5, 0, 1, null)]);

        var added = PlanComparison.Compare(Terms(), Terms(applications: [SuitesTerms(), timeLinks]));
        var removed = PlanComparison.Compare(Terms(applications: [SuitesTerms(), timeLinks]), Terms());

        Assert.Equal([new PlanDifference(PlanDifferenceType.ApplicationAdded, PlanDifferenceEffect.Better, TimeLinks, null, null, null)], added);
        Assert.Equal([new PlanDifference(PlanDifferenceType.ApplicationRemoved, PlanDifferenceEffect.Worse, TimeLinks, null, null, null)], removed);
    }

    [Fact]
    public void AFeatureSwitchedOff_OrMissing_IsWorse_AndSwitchedOn_IsBetter()
    {
        var exportOff = ExportTerms with { IsEnabled = false };

        var switchedOff = PlanComparison.Compare(Terms(), Terms(applications: SuitesTerms(UsersTerms, ProjectsTerms, exportOff)));
        var missing = PlanComparison.Compare(Terms(), Terms(applications: SuitesTerms(UsersTerms, ProjectsTerms)));
        var switchedOn = PlanComparison.Compare(Terms(applications: SuitesTerms(UsersTerms, ProjectsTerms, exportOff)), Terms());
        var newlyIncluded = PlanComparison.Compare(Terms(applications: SuitesTerms(UsersTerms, ProjectsTerms)), Terms());

        var off = new PlanDifference(PlanDifferenceType.FeatureDisabled, PlanDifferenceEffect.Worse, Suites, Export, null, null);
        var on = new PlanDifference(PlanDifferenceType.FeatureEnabled, PlanDifferenceEffect.Better, Suites, Export, null, null);
        Assert.Equal([off], switchedOff);
        Assert.Equal([off], missing);
        Assert.Equal([on], switchedOn);
        Assert.Equal([on], newlyIncluded);
    }

    [Theory]
    [InlineData(25, PlanDifferenceEffect.Better)]
    [InlineData(15, PlanDifferenceEffect.Worse)]
    public void AQuantityChange_IsBetterWhenItGoesUp(int quantity, PlanDifferenceEffect effect)
    {
        var next = Terms(applications: SuitesTerms(UsersTerms with { Quantity = quantity }, ProjectsTerms, ExportTerms));

        var difference = Assert.Single(PlanComparison.Compare(Terms(), next));

        Assert.Equal(new PlanDifference(PlanDifferenceType.Quantity, effect, Suites, Users, "20", quantity.ToString()), difference);
    }

    [Fact]
    public void Unlimited_ToLimited_IsWorse_AndBack_IsBetter()
    {
        var unlimitedProjects = ProjectsTerms with { IsUnlimited = true, Quantity = null };
        var unlimited = Terms(applications: SuitesTerms(UsersTerms, unlimitedProjects, ExportTerms));

        Assert.Equal(
            [new PlanDifference(PlanDifferenceType.BecameLimited, PlanDifferenceEffect.Worse, Suites, Projects, "unlimited", "50")],
            PlanComparison.Compare(unlimited, Terms()));
        Assert.Equal(
            [new PlanDifference(PlanDifferenceType.BecameUnlimited, PlanDifferenceEffect.Better, Suites, Projects, "50", "unlimited")],
            PlanComparison.Compare(Terms(), unlimited));
    }

    [Fact]
    public void ExtrasChanges_AreReported()
    {
        var next = Terms(applications: SuitesTerms(
            UsersTerms with { MaxAdditionalQuantity = 5, AdditionalQuantityStep = 1, ExtraUnitAmount = 350m },
            ProjectsTerms,
            ExportTerms));

        Assert.Equal(
            [
                new PlanDifference(PlanDifferenceType.MaxAdditionalQuantity, PlanDifferenceEffect.Worse, Suites, Users, "10", "5"),
                new PlanDifference(PlanDifferenceType.AdditionalQuantityStep, PlanDifferenceEffect.Neutral, Suites, Users, "5", "1"),
                new PlanDifference(PlanDifferenceType.ExtraUnitAmount, PlanDifferenceEffect.Worse, Suites, Users, "300", "350")
            ],
            PlanComparison.Compare(Terms(), next));
    }

    [Fact]
    public void ACheaperExtraPrice_AndMoreExtras_AreBetter()
    {
        var next = Terms(applications: SuitesTerms(UsersTerms with { MaxAdditionalQuantity = 20, ExtraUnitAmount = 250m }, ProjectsTerms, ExportTerms));

        Assert.Equal(
            [PlanDifferenceEffect.Better, PlanDifferenceEffect.Better],
            PlanComparison.Compare(Terms(), next).Select(difference => difference.Effect));
    }

    [Fact]
    public void SeveralChanges_AreAllReported_HeaderFirst_ThenApplications_ThenRemovedApplications()
    {
        var timeLinks = new PlanApplicationTerms(TimeLinks, [new PlanFeatureTerms(ApplicationFeatures.TimeLinksUsersId, true, false, 5, 0, 1, null)]);
        var current = Terms(applications: [SuitesTerms(), timeLinks]);
        var next = Terms(6000m, interval: BillingInterval.Yearly,
            applications: SuitesTerms(UsersTerms with { Quantity = 15 }, ProjectsTerms, ExportTerms with { IsEnabled = false }));

        Assert.Equal(
            [
                PlanDifferenceType.Price, PlanDifferenceType.Interval, PlanDifferenceType.Quantity,
                PlanDifferenceType.FeatureDisabled, PlanDifferenceType.ApplicationRemoved
            ],
            PlanComparison.Compare(current, next).Select(difference => difference.Type));
    }

    [Fact]
    public void ASubscriptionCopy_ComparedWithThePlanItCameFrom_HasNoDifferences()
    {
        var (plan, version, price, extras) = SamplePlan();
        var subscription = CopyOf(version, price, extras);

        var fromPlan = PlanTerms.FromPlan(plan, version, price, extras);
        var fromSubscription = PlanTerms.FromSubscription(subscription);

        Assert.Empty(PlanComparison.Compare(fromSubscription, fromPlan));
        Assert.Equal(300m, fromPlan.Applications.Single().Features.Single(feature => feature.ApplicationFeatureId == Users).ExtraUnitAmount);
        Assert.Null(fromPlan.Applications.Single().Features.Single(feature => feature.ApplicationFeatureId == Projects).ExtraUnitAmount);
    }

    [Fact]
    public void FromPlan_IgnoresExtrasOfOtherRegions()
    {
        var (plan, version, price, extras) = SamplePlan();
        var otherRegion = new BillingPlanPriceFeatureExtra
        {
            Id = Guid.NewGuid(),
            BillingPlanPriceId = Guid.NewGuid(),
            BillingPlanFeatureId = extras.Single().BillingPlanFeatureId,
            ExtraUnitAmount = 10m
        };

        var terms = PlanTerms.FromPlan(plan, version, price, [.. extras, otherRegion]);

        Assert.Equal(300m, terms.Applications.Single().Features.Single(feature => feature.ApplicationFeatureId == Users).ExtraUnitAmount);
    }

    [Fact]
    public void FromSubscription_NeedsThePriceCopyLoaded()
    {
        Assert.Throws<InvalidOperationException>(() => PlanTerms.FromSubscription(new TenantSubscription()));
    }

    private static (BillingPlan Plan, BillingPlanVersion Version, BillingPlanPrice Price, List<BillingPlanPriceFeatureExtra> Extras) SamplePlan()
    {
        var users = new BillingPlanFeature
        {
            Id = Guid.NewGuid(), ApplicationId = Suites, ApplicationFeatureId = Users, IsEnabled = true,
            Quantity = 20, MaxAdditionalQuantity = 10, AdditionalQuantityStep = 5
        };
        var projects = new BillingPlanFeature
        {
            Id = Guid.NewGuid(), ApplicationId = Suites, ApplicationFeatureId = Projects, IsEnabled = true, IsUnlimited = true
        };
        var version = new BillingPlanVersion
        {
            Id = Guid.NewGuid(),
            Applications = [new BillingPlanApplication { Id = Guid.NewGuid(), ApplicationId = Suites, Features = [users, projects] }]
        };
        var price = new BillingPlanPrice { Id = Guid.NewGuid(), Currency = Currency.PKR, Amount = 5000m };
        var extras = new List<BillingPlanPriceFeatureExtra>
        {
            new() { Id = Guid.NewGuid(), BillingPlanPriceId = price.Id, BillingPlanFeatureId = users.Id, ExtraUnitAmount = 300m }
        };
        return (new BillingPlan { Interval = BillingInterval.Monthly }, version, price, extras);
    }

    private static TenantSubscription CopyOf(BillingPlanVersion version, BillingPlanPrice price, List<BillingPlanPriceFeatureExtra> extras)
    {
        var features = version.Applications.Single().Features
            .Select(feature => new SubscriptionPlanFeature
            {
                Id = Guid.NewGuid(),
                ApplicationId = feature.ApplicationId,
                ApplicationFeatureId = feature.ApplicationFeatureId,
                IsEnabled = feature.IsEnabled,
                IsUnlimited = feature.IsUnlimited,
                Quantity = feature.Quantity,
                MaxAdditionalQuantity = feature.MaxAdditionalQuantity,
                AdditionalQuantityStep = feature.AdditionalQuantityStep
            })
            .ToList();
        var usersCopy = features.Single(feature => feature.ApplicationFeatureId == Users);

        return new TenantSubscription
        {
            PlanPrice = new SubscriptionPlanPrice
            {
                Amount = price.Amount,
                Currency = price.Currency,
                Interval = BillingInterval.Monthly,
                FeatureExtras = [new SubscriptionPlanPriceFeatureExtra { SubscriptionPlanFeatureId = usersCopy.Id, ExtraUnitAmount = extras.Single().ExtraUnitAmount }]
            },
            PlanApplications = [new SubscriptionPlanApplication { ApplicationId = Suites, Features = features }]
        };
    }
}
