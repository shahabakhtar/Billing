using Billing.Application.Common;
using Billing.Core.Domain.Common;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Core.Domain.Entities.Emails;
using Billing.Core.Domain.Entities.Files;
using Billing.Infrastructure.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.Reflection;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ICurrentTenant _emptyTenant = new CurrentTenant(Guid.Empty);
    private readonly Guid _currentUserId;

    private ICurrentTenant Tenant =>
        _httpContextAccessor.HttpContext != null
            ? _httpContextAccessor.GetCurrentTenant()
            : _emptyTenant;

    #region Applications

    public DbSet<ProductApplication> Applications => Set<ProductApplication>();
    public DbSet<ApplicationFeature> ApplicationFeatures => Set<ApplicationFeature>();
    public DbSet<ApplicationFeatureHistory> ApplicationFeatureHistory => Set<ApplicationFeatureHistory>();

    #endregion

    #region Organizations

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<OrganizationDetail> OrganizationDetails => Set<OrganizationDetail>();
    public DbSet<OrganizationSettings> OrganizationSettings => Set<OrganizationSettings>();
    public DbSet<OrganizationApplication> OrganizationApplications => Set<OrganizationApplication>();
    public DbSet<OrganizationGatewayCustomer> OrganizationGatewayCustomers => Set<OrganizationGatewayCustomer>();
    public DbSet<Address> Addresses => Set<Address>();
    public DbSet<CompanyProfile> CompanyProfiles => Set<CompanyProfile>();

    #endregion

    #region Regions

    public DbSet<BillingRegion> BillingRegions => Set<BillingRegion>();
    public DbSet<Country> Countries => Set<Country>();
    public DbSet<BillingCountry> BillingCountries => Set<BillingCountry>();
    public DbSet<BillingRegionGateway> BillingRegionGateways => Set<BillingRegionGateway>();

    #endregion

    #region Gateways

    public DbSet<BillingGateway> BillingGateways => Set<BillingGateway>();

    #endregion

    #region Plans

    public DbSet<BillingPlan> BillingPlans => Set<BillingPlan>();
    public DbSet<BillingPlanVersion> BillingPlanVersions => Set<BillingPlanVersion>();
    public DbSet<BillingPlanApplication> BillingPlanApplications => Set<BillingPlanApplication>();
    public DbSet<BillingPlanFeature> BillingPlanFeatures => Set<BillingPlanFeature>();
    public DbSet<BillingPlanPrice> BillingPlanPrices => Set<BillingPlanPrice>();
    public DbSet<BillingPlanPriceFeatureExtra> BillingPlanPriceFeatureExtras => Set<BillingPlanPriceFeatureExtra>();

    #endregion

    #region Presentation

    public DbSet<BillingPlanPresentation> BillingPlanPresentations => Set<BillingPlanPresentation>();
    public DbSet<BillingPlanPresentationSection> BillingPlanPresentationSections => Set<BillingPlanPresentationSection>();
    public DbSet<BillingPlanPresentationItem> BillingPlanPresentationItems => Set<BillingPlanPresentationItem>();

    #endregion

    #region Subscriptions

    public DbSet<TenantSubscription> TenantSubscriptions => Set<TenantSubscription>();
    public DbSet<SubscriptionPlanPrice> SubscriptionPlanPrices => Set<SubscriptionPlanPrice>();
    public DbSet<SubscriptionPlanPriceFeatureExtra> SubscriptionPlanPriceFeatureExtras => Set<SubscriptionPlanPriceFeatureExtra>();
    public DbSet<SubscriptionPlanApplication> SubscriptionPlanApplications => Set<SubscriptionPlanApplication>();
    public DbSet<SubscriptionPlanFeature> SubscriptionPlanFeatures => Set<SubscriptionPlanFeature>();
    public DbSet<TenantFeatureAdjustment> TenantFeatureAdjustments => Set<TenantFeatureAdjustment>();
    public DbSet<TenantSubscriptionChange> TenantSubscriptionChanges => Set<TenantSubscriptionChange>();
    public DbSet<CustomerBalanceEntry> CustomerBalanceEntries => Set<CustomerBalanceEntry>();
    public DbSet<TenantFeatureOverride> TenantFeatureOverrides => Set<TenantFeatureOverride>();
    public DbSet<UsageCounter> UsageCounters => Set<UsageCounter>();

    #endregion

    #region Invoices

    public DbSet<BillingInvoice> BillingInvoices => Set<BillingInvoice>();
    public DbSet<BillingInvoiceLine> BillingInvoiceLines => Set<BillingInvoiceLine>();
    public DbSet<BillingInvoicePayment> BillingInvoicePayments => Set<BillingInvoicePayment>();
    public DbSet<InvoiceNumberCounter> InvoiceNumberCounters => Set<InvoiceNumberCounter>();
    public DbSet<InvoiceDueDateExtension> InvoiceDueDateExtensions => Set<InvoiceDueDateExtension>();
    public DbSet<BillingWebhookEvent> BillingWebhookEvents => Set<BillingWebhookEvent>();
    public DbSet<AppFile> AppFiles => Set<AppFile>();

    #endregion

    #region Emails

    public DbSet<EmailOutboxMessage> EmailOutboxMessages => Set<EmailOutboxMessage>();

    #endregion

    #region Users

    /// <summary>Shadow column holding lower("Email"), generated by the database.</summary>
    public const string UserEmailLower = "EmailLower";

    /// <summary>The unique index that keeps emails unique, ignoring case.</summary>
    public const string UserEmailIndex = "IX_Users_Email_Lower";
    public const string SucceededPaymentIndex = "IX_BillingInvoicePayments_OneSucceeded";

    public const string OrganizationSlugIndex = "IX_Organizations_Slug";

    public const string RoleNameLower = "NameLower";
    public const string RoleNameIndex = "IX_Roles_Portal_Name_Lower";

    public const string RegionCodeIndex = "IX_BillingRegions_Code";
    public const string PlanCodeIndex = "IX_BillingPlans_Code";
    public const string PlanNameLower = "NameLower";
    public const string PlanNameIndex = "IX_BillingPlans_Name_Lower";
    // The name Postgres gave it when it was created (cut to 63 characters).
    public const string PlanActivePriceIndex = "IX_BillingPlanPrices_BillingPlanVersionId_BillingRegionId_Bill~";
    public const string RegionNameLower = "NameLower";
    public const string RegionNameIndex = "IX_BillingRegions_Name_Lower";
    public const string BillingCountryCodeIndex = "IX_BillingCountries_CountryCode";

    public DbSet<User> Users => Set<User>();
    public DbSet<UserApplicationAccount> UserApplicationAccounts => Set<UserApplicationAccount>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserActionToken> UserActionTokens => Set<UserActionToken>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserLoginToken> UserLoginTokens => Set<UserLoginToken>();
    public DbSet<UserLoginHistory> UserLoginHistories => Set<UserLoginHistory>();

    #endregion

    public AppDbContext(DbContextOptions<AppDbContext> options, IHttpContextAccessor httpContextAccessor) : base(options)
    {
        _httpContextAccessor = httpContextAccessor;
        var userId = httpContextAccessor.GetCurrentUserId();
        _currentUserId = userId ?? Guid.Empty;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        #region Applications

        modelBuilder.Entity<ProductApplication>()
            .HasIndex(application => application.Code)
            .IsUnique();
        modelBuilder.Entity<ApplicationFeature>()
            .HasIndex(feature => new { feature.ApplicationId, feature.Code })
            .IsUnique();
        modelBuilder.Entity<ApplicationFeature>()
            .HasOne(feature => feature.Application)
            .WithMany(application => application.Features)
            .HasForeignKey(feature => feature.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ApplicationFeature>(feature =>
        {
            feature.HasOne(entity => entity.ParentFeature)
                .WithMany()
                .HasForeignKey(entity => entity.ParentFeatureId)
                .OnDelete(DeleteBehavior.Restrict);
            feature.ToTable(table => table.HasCheckConstraint("CK_ApplicationFeatures_Parent", "\"ParentFeatureId\" <> \"Id\""));
            feature.Property(entity => entity.DisabledMessage).HasMaxLength(500);
            feature.ToTable(table => table.HasCheckConstraint(
                "CK_ApplicationFeatures_Disabled",
                "(NOT \"IsDisabled\" AND \"DisabledReason\" IS NULL AND \"DisabledMessage\" IS NULL AND \"DisabledUntil\" IS NULL AND \"DisabledAt\" IS NULL AND \"DisabledBy\" IS NULL)"
                + " OR (\"IsDisabled\" AND \"DisabledReason\" IS NOT NULL AND \"DisabledAt\" IS NOT NULL AND \"DisabledBy\" IS NOT NULL"
                + " AND (\"DisabledReason\" <> 4 OR btrim(coalesce(\"DisabledMessage\", '')) <> '')"
                + " AND (\"DisabledReason\" <> 3 OR \"DisabledUntil\" IS NULL))"));
        });
        modelBuilder.Entity<ApplicationFeatureHistory>(history =>
        {
            history.HasOne(entity => entity.ApplicationFeature)
                .WithMany()
                .HasForeignKey(entity => entity.ApplicationFeatureId)
                .OnDelete(DeleteBehavior.Restrict);
            history.HasIndex(entity => new { entity.ApplicationFeatureId, entity.ChangedAt });
            history.Property(entity => entity.Message).HasMaxLength(500);
            history.ToTable(table => table.HasCheckConstraint(
                "CK_ApplicationFeatureHistory_Reason",
                "(\"Change\" = 0 AND \"Reason\" IS NOT NULL AND (\"Reason\" <> 4 OR btrim(coalesce(\"Message\", '')) <> ''))"
                + " OR (\"Change\" <> 0 AND \"Reason\" IS NULL AND \"Message\" IS NULL AND \"Until\" IS NULL)"));
            history.ToTable(table => table.HasCheckConstraint(
                "CK_ApplicationFeatureHistory_ChangedBy",
                "(\"Change\" = 2) = (\"ChangedBy\" IS NULL)"));
        });

        #endregion

        #region Organizations

        modelBuilder.Entity<Organization>()
            .HasIndex(organization => organization.Slug)
            .IsUnique()
            .HasDatabaseName(OrganizationSlugIndex);
        modelBuilder.Entity<OrganizationApplication>(link =>
        {
            link.HasOne(entity => entity.Organization)
                .WithMany(organization => organization.Applications)
                .HasForeignKey(entity => entity.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
            link.HasOne(entity => entity.Application)
                .WithMany()
                .HasForeignKey(entity => entity.ApplicationId)
                .OnDelete(DeleteBehavior.Restrict);
            link.Property(entity => entity.ExternalOrganizationId).HasMaxLength(100);
            link.Property(entity => entity.DeactivationReason).HasMaxLength(500);
            link.HasIndex(entity => new { entity.OrganizationId, entity.ApplicationId }).IsUnique();
            link.HasIndex(entity => new { entity.ApplicationId, entity.ExternalOrganizationId }).IsUnique();
            link.ToTable(table => table.HasCheckConstraint(
                "CK_OrganizationApplications_ExternalOrganizationId", "length(\"ExternalOrganizationId\") > 0"));
        });
        modelBuilder.Entity<Organization>()
            .HasOne(organization => organization.Detail)
            .WithOne(detail => detail.Organization)
            .HasForeignKey<OrganizationDetail>(detail => detail.TenantId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Organization>()
            .HasOne(organization => organization.Settings)
            .WithOne(settings => settings.Organization)
            .HasForeignKey<OrganizationSettings>(settings => settings.TenantId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<OrganizationDetail>()
            .HasOne(detail => detail.OwnerUser)
            .WithMany()
            .HasForeignKey(detail => detail.OwnerUserId)
            .OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<OrganizationDetail>()
            .HasOne(detail => detail.Address)
            .WithMany()
            .HasForeignKey(detail => detail.AddressId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CompanyProfile>()
            .Property(profile => profile.Version)
            .IsRowVersion();
        modelBuilder.Entity<CompanyProfile>()
            .HasOne(profile => profile.Address)
            .WithMany()
            .HasForeignKey(profile => profile.AddressId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Address>().Property(address => address.CountryCode).HasMaxLength(2);
        modelBuilder.Entity<Address>()
            .HasOne(address => address.Country)
            .WithMany()
            .HasForeignKey(address => address.CountryCode)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<OrganizationDetail>().Property(detail => detail.CountryCode).HasMaxLength(2);
        modelBuilder.Entity<OrganizationDetail>()
            .HasOne(detail => detail.Country)
            .WithMany()
            .HasForeignKey(detail => detail.CountryCode)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<OrganizationGatewayCustomer>()
            .HasIndex(c => new { c.OrganizationId, c.BillingGatewayId })
            .IsUnique()
            .HasDatabaseName("IX_OrganizationGatewayCustomers_OrgGateway");
        modelBuilder.Entity<OrganizationGatewayCustomer>().Property(c => c.ExternalCustomerId).HasMaxLength(200);
        modelBuilder.Entity<OrganizationGatewayCustomer>()
            .HasOne(c => c.Organization)
            .WithMany()
            .HasForeignKey(c => c.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<OrganizationGatewayCustomer>()
            .HasOne(c => c.Gateway)
            .WithMany()
            .HasForeignKey(c => c.BillingGatewayId)
            .OnDelete(DeleteBehavior.Restrict);

        #endregion

        #region Regions

        modelBuilder.Entity<BillingRegion>()
            .HasIndex(region => region.Code)
            .IsUnique()
            .HasDatabaseName(RegionCodeIndex);
        modelBuilder.Entity<BillingRegion>().Property(region => region.Code).HasMaxLength(20);
        modelBuilder.Entity<BillingRegion>().Property(region => region.Name).HasMaxLength(100);
        // Region names are unique ignoring case (same shadow-column approach as emails and role names).
        modelBuilder.Entity<BillingRegion>()
            .Property<string>(RegionNameLower)
            .HasComputedColumnSql("lower(\"Name\")", stored: true);
        modelBuilder.Entity<BillingRegion>()
            .HasIndex(RegionNameLower)
            .IsUnique()
            .HasDatabaseName(RegionNameIndex);
        modelBuilder.Entity<BillingRegion>()
            .HasIndex(region => region.IsDefault)
            .IsUnique()
            .HasFilter("\"IsDefault\" = TRUE")
            .HasDatabaseName("IX_BillingRegions_OneDefault");
        modelBuilder.Entity<BillingRegion>()
            .ToTable(table => table.HasCheckConstraint("CK_BillingRegions_DefaultIsActive", "NOT \"IsDefault\" OR \"IsActive\""));
        modelBuilder.Entity<BillingRegion>()
            .HasMany(region => region.Countries)
            .WithOne(country => country.Region)
            .HasForeignKey(country => country.BillingRegionId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingRegion>()
            .HasMany(region => region.Gateways)
            .WithOne(gateway => gateway.Region)
            .HasForeignKey(gateway => gateway.BillingRegionId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Country>().HasKey(country => country.Code);
        modelBuilder.Entity<Country>().Property(country => country.Code).HasMaxLength(2);
        modelBuilder.Entity<Country>().Property(country => country.Name).HasMaxLength(100);
        modelBuilder.Entity<BillingCountry>().Property(country => country.CountryCode).HasMaxLength(2);
        modelBuilder.Entity<BillingCountry>()
            .HasIndex(country => country.CountryCode)
            .IsUnique()
            .HasDatabaseName(BillingCountryCodeIndex);
        modelBuilder.Entity<BillingCountry>()
            .HasOne(country => country.Country)
            .WithMany()
            .HasForeignKey(country => country.CountryCode)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingRegionGateway>()
            .HasIndex(gateway => new { gateway.BillingRegionId, gateway.BillingGatewayId })
            .IsUnique();
        modelBuilder.Entity<BillingRegionGateway>()
            .HasOne(gateway => gateway.Gateway)
            .WithMany()
            .HasForeignKey(gateway => gateway.BillingGatewayId)
            .OnDelete(DeleteBehavior.Restrict);

        #endregion

        #region Gateways

        modelBuilder.Entity<BillingGateway>()
            .HasIndex(gateway => gateway.Code)
            .IsUnique();

        #endregion

        #region Plans

        modelBuilder.Entity<BillingPlan>()
            .HasIndex(plan => plan.Code)
            .IsUnique()
            .HasDatabaseName(PlanCodeIndex);
        modelBuilder.Entity<BillingPlan>().Property(plan => plan.Code).HasMaxLength(40);
        modelBuilder.Entity<BillingPlan>().Property(plan => plan.Name).HasMaxLength(100);
        modelBuilder.Entity<BillingPlan>().Property(plan => plan.Description).HasMaxLength(1000);
        // Plan names are unique ignoring case, like region names.
        modelBuilder.Entity<BillingPlan>()
            .Property<string>(PlanNameLower)
            .HasComputedColumnSql("lower(\"Name\")", stored: true);
        modelBuilder.Entity<BillingPlan>()
            .HasIndex(PlanNameLower)
            .IsUnique()
            .HasDatabaseName(PlanNameIndex);
        // At most one Unrestricted plan.
        modelBuilder.Entity<BillingPlan>()
            .HasIndex(plan => plan.IsUnrestricted)
            .IsUnique()
            .HasFilter("\"IsUnrestricted\"")
            .HasDatabaseName("IX_BillingPlans_IsUnrestricted");
        modelBuilder.Entity<BillingPlan>()
            .Property(plan => plan.Version)
            .IsRowVersion();
        modelBuilder.Entity<BillingPlan>()
            .HasMany(plan => plan.Versions)
            .WithOne(version => version.Plan)
            .HasForeignKey(version => version.BillingPlanId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BillingPlanVersion>()
            .HasIndex(version => new { version.BillingPlanId, version.VersionNumber })
            .IsUnique();
        modelBuilder.Entity<BillingPlanVersion>()
            .ToTable(table => table.HasCheckConstraint("CK_BillingPlanVersions_TrialDays", "\"TrialDays\" BETWEEN 0 AND 365"));
        modelBuilder.Entity<BillingPlanVersion>()
            .ToTable(table => table.HasCheckConstraint("CK_BillingPlanVersions_PublishSchedule",
                "(\"PublishScheduledAt\" IS NULL) = (\"PublishScheduledBy\" IS NULL)"));
        modelBuilder.Entity<BillingPlanVersion>()
            .Property(version => version.PublishFailedReason)
            .HasMaxLength(2000);
        modelBuilder.Entity<BillingPlanVersion>()
            .HasIndex(version => version.PublishScheduledAt)
            .HasFilter("\"PublishScheduledAt\" IS NOT NULL");
        modelBuilder.Entity<BillingPlanVersion>()
            .HasIndex(version => version.BillingPlanId)
            .IsUnique()
            .HasFilter("\"IsCurrent\" = TRUE");
        modelBuilder.Entity<BillingPlanVersion>()
            .Property(version => version.Version)
            .IsRowVersion();
        modelBuilder.Entity<BillingPlanVersion>()
            .HasOne(version => version.ReplacedVersion)
            .WithMany()
            .HasForeignKey(version => version.ReplacedVersionId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingPlanVersion>()
            .HasMany(version => version.Applications)
            .WithOne(planApplication => planApplication.Version)
            .HasForeignKey(planApplication => planApplication.BillingPlanVersionId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BillingPlanApplication>()
            .HasIndex(planApplication => new { planApplication.BillingPlanVersionId, planApplication.ApplicationId })
            .IsUnique();
        modelBuilder.Entity<BillingPlanApplication>()
            .HasOne(planApplication => planApplication.Application)
            .WithMany()
            .HasForeignKey(planApplication => planApplication.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
        // A plan feature carries its ApplicationId so both composite keys below force it to match the plan application.
        modelBuilder.Entity<BillingPlanApplication>()
            .HasAlternateKey(planApplication => new { planApplication.Id, planApplication.ApplicationId });
        modelBuilder.Entity<ApplicationFeature>()
            .HasAlternateKey(feature => new { feature.Id, feature.ApplicationId });
        modelBuilder.Entity<BillingPlanApplication>()
            .HasMany(planApplication => planApplication.Features)
            .WithOne(feature => feature.PlanApplication)
            .HasForeignKey(feature => new { feature.BillingPlanApplicationId, feature.ApplicationId })
            .HasPrincipalKey(planApplication => new { planApplication.Id, planApplication.ApplicationId })
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BillingPlanVersion>()
            .HasMany(version => version.Prices)
            .WithOne(price => price.Version)
            .HasForeignKey(price => price.BillingPlanVersionId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BillingPlanFeature>()
            .HasIndex(feature => new { feature.BillingPlanApplicationId, feature.ApplicationFeatureId })
            .IsUnique();
        modelBuilder.Entity<BillingPlanFeature>()
            .ToTable(table =>
            {
                table.HasCheckConstraint("CK_BillingPlanFeatures_Quantity", "\"Quantity\" IS NULL OR \"Quantity\" >= 0");
                table.HasCheckConstraint("CK_BillingPlanFeatures_AdditionalQuantityStep", "\"AdditionalQuantityStep\" >= 1");
                table.HasCheckConstraint(
                    "CK_BillingPlanFeatures_MaxAdditionalQuantity",
                    "\"MaxAdditionalQuantity\" >= 0 AND \"MaxAdditionalQuantity\" % \"AdditionalQuantityStep\" = 0");
                table.HasCheckConstraint(
                    "CK_BillingPlanFeatures_Unlimited",
                    "NOT \"IsUnlimited\" OR (\"Quantity\" IS NULL AND \"MaxAdditionalQuantity\" = 0)");
            });
        modelBuilder.Entity<BillingPlanFeature>()
            .HasOne(feature => feature.ApplicationFeature)
            .WithMany()
            .HasForeignKey(feature => new { feature.ApplicationFeatureId, feature.ApplicationId })
            .HasPrincipalKey(applicationFeature => new { applicationFeature.Id, applicationFeature.ApplicationId })
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingPlanPrice>()
            .HasIndex(price => new { price.BillingPlanVersionId, price.BillingRegionId, price.BillingGatewayId })
            .IsUnique()
            .HasFilter("\"IsActive\" = TRUE")
            .HasDatabaseName(PlanActivePriceIndex);
        modelBuilder.Entity<BillingPlanPrice>()
            .Property(price => price.Amount)
            .HasPrecision(18, 2);
        modelBuilder.Entity<BillingPlanPrice>()
            .HasOne(price => price.Region)
            .WithMany()
            .HasForeignKey(price => price.BillingRegionId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingPlanPrice>()
            .HasOne(price => price.ReplacedPrice)
            .WithMany()
            .HasForeignKey(price => price.ReplacedPriceId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingPlanPrice>()
            .HasOne(price => price.Gateway)
            .WithMany()
            .HasForeignKey(price => price.BillingGatewayId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingPlanPriceFeatureExtra>()
            .HasIndex(extra => new { extra.BillingPlanPriceId, extra.BillingPlanFeatureId })
            .IsUnique();
        modelBuilder.Entity<BillingPlanPriceFeatureExtra>()
            .Property(extra => extra.ExtraUnitAmount)
            .HasPrecision(18, 2);
        modelBuilder.Entity<BillingPlanPriceFeatureExtra>()
            .HasOne(extra => extra.Price)
            .WithMany(price => price.FeatureExtras)
            .HasForeignKey(extra => extra.BillingPlanPriceId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BillingPlanPriceFeatureExtra>()
            .HasOne(extra => extra.PlanFeature)
            .WithMany()
            .HasForeignKey(extra => extra.BillingPlanFeatureId)
            // A draft feature removed in a save takes its extra prices with it; the database still refuses to delete a
            // feature that other rows point at.
            .OnDelete(DeleteBehavior.ClientCascade);

        #endregion

        #region Presentation

        modelBuilder.Entity<BillingPlanPresentation>()
            .Property(presentation => presentation.Version)
            .IsRowVersion();
        modelBuilder.Entity<BillingPlanPresentation>()
            .HasOne(presentation => presentation.PlanApplication)
            .WithMany(planApplication => planApplication.Presentations)
            .HasForeignKey(presentation => presentation.BillingPlanApplicationId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BillingPlanPresentation>()
            .HasMany(presentation => presentation.Sections)
            .WithOne(section => section.Presentation)
            .HasForeignKey(section => section.PresentationId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BillingPlanPresentationSection>()
            .Property(section => section.Configuration)
            .HasColumnType("jsonb");
        modelBuilder.Entity<BillingPlanPresentationSection>()
            .HasMany(section => section.Items)
            .WithOne(item => item.Section)
            .HasForeignKey(item => item.SectionId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BillingPlanPresentationItem>()
            .Property(item => item.Configuration)
            .HasColumnType("jsonb");
        modelBuilder.Entity<BillingPlanPresentationItem>()
            .HasOne(item => item.Parent)
            .WithMany(item => item.Children)
            .HasForeignKey(item => item.ParentItemId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingPlanPresentationItem>()
            .HasOne(item => item.ApplicationFeature)
            .WithMany()
            .HasForeignKey(item => item.ApplicationFeatureId)
            .OnDelete(DeleteBehavior.SetNull);

        #endregion

        #region Subscriptions

        modelBuilder.Entity<TenantSubscription>()
            .HasIndex(subscription => new { subscription.TenantId, subscription.StartedAt });
        modelBuilder.Entity<TenantSubscription>()
            .HasIndex(subscription => subscription.TenantId)
            .IsUnique()
            .HasFilter("\"IsCurrent\" = TRUE");
        modelBuilder.Entity<TenantSubscription>()
            .Property(subscription => subscription.Version)
            .IsRowVersion();
        modelBuilder.Entity<TenantSubscription>()
            .ToTable(table =>
            {
                table.HasCheckConstraint("CK_TenantSubscriptions_Period", "\"CurrentPeriodEnd\" > \"CurrentPeriodStart\"");
                // A cancelled subscription is history and can never be current.
                table.HasCheckConstraint(
                    "CK_TenantSubscriptions_Current",
                    $"NOT \"IsCurrent\" OR \"Status\" <> {(int)SubscriptionStatus.Cancelled}");
                table.HasCheckConstraint(
                    "CK_TenantSubscriptions_CancellationReason",
                    $"(\"Status\" = {(int)SubscriptionStatus.Cancelled}) = (\"CancellationReason\" IS NOT NULL)");
            });
        modelBuilder.Entity<TenantSubscription>()
            .HasOne(subscription => subscription.BillingPlanVersion)
            .WithMany()
            .HasForeignKey(subscription => subscription.BillingPlanVersionId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TenantSubscription>()
            .HasOne(subscription => subscription.BillingPlanPrice)
            .WithMany()
            .HasForeignKey(subscription => subscription.BillingPlanPriceId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TenantSubscription>()
            .HasOne(subscription => subscription.Country)
            .WithMany()
            .HasForeignKey(subscription => subscription.CountryCode)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TenantSubscription>().Property(subscription => subscription.CountryCode).HasMaxLength(2);
        ConfigureSubscriptionSnapshot(modelBuilder);
        modelBuilder.Entity<TenantFeatureAdjustment>()
            .HasIndex(adjustment => new { adjustment.TenantSubscriptionId, adjustment.ApplicationFeatureId, adjustment.Status });
        modelBuilder.Entity<TenantFeatureAdjustment>()
            .Property(adjustment => adjustment.Version)
            .IsRowVersion();
        modelBuilder.Entity<TenantFeatureAdjustment>()
            .Property(adjustment => adjustment.UnitPriceSnapshot)
            .HasPrecision(18, 2);
        modelBuilder.Entity<TenantFeatureAdjustment>()
            .Property(adjustment => adjustment.FullPeriodAmount)
            .HasPrecision(18, 2);
        modelBuilder.Entity<TenantFeatureAdjustment>()
            .Property(adjustment => adjustment.ChargedAmount)
            .HasPrecision(18, 2);
        modelBuilder.Entity<TenantFeatureAdjustment>()
            .HasOne(adjustment => adjustment.Subscription)
            .WithMany(subscription => subscription.FeatureAdjustments)
            .HasForeignKey(adjustment => adjustment.TenantSubscriptionId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TenantFeatureAdjustment>()
            .HasOne(adjustment => adjustment.ApplicationFeature)
            .WithMany()
            .HasForeignKey(adjustment => adjustment.ApplicationFeatureId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TenantFeatureAdjustment>()
            .HasOne(adjustment => adjustment.BillingPlanPrice)
            .WithMany()
            .HasForeignKey(adjustment => adjustment.BillingPlanPriceId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TenantFeatureAdjustment>()
            .HasOne<BillingInvoice>()
            .WithMany()
            .HasForeignKey(adjustment => adjustment.BillingInvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TenantSubscriptionChange>()
            .HasIndex(change => new { change.TenantId, change.CreatedAt });
        modelBuilder.Entity<TenantSubscriptionChange>()
            .Property(change => change.CreditAmount)
            .HasPrecision(18, 2);
        modelBuilder.Entity<TenantSubscriptionChange>().Property(change => change.Reason).HasMaxLength(1000);
        modelBuilder.Entity<TenantSubscriptionChange>()
            .ToTable(table =>
            {
                table.HasCheckConstraint("CK_TenantSubscriptionChanges_Credit", "\"CreditAmount\" >= 0");
                // An admin change names the admin and gives a reason.
                table.HasCheckConstraint(
                    "CK_TenantSubscriptionChanges_Admin",
                    "NOT \"ChangedByAdmin\" OR (\"ChangedBy\" IS NOT NULL AND btrim(coalesce(\"Reason\", '')) <> '')");
            });
        modelBuilder.Entity<CustomerBalanceEntry>().Property(entry => entry.Amount).HasPrecision(18, 2);
        modelBuilder.Entity<CustomerBalanceEntry>().Property(entry => entry.Description).HasMaxLength(1000);
        modelBuilder.Entity<CustomerBalanceEntry>()
            .HasIndex(entry => new { entry.TenantId, entry.CreatedAt });
        modelBuilder.Entity<CustomerBalanceEntry>()
            .ToTable(table =>
            {
                table.HasCheckConstraint("CK_CustomerBalanceEntries_Amount", "\"Amount\" <> 0");
                table.HasCheckConstraint("CK_CustomerBalanceEntries_Description", "btrim(\"Description\") <> ''");
            });
        modelBuilder.Entity<CustomerBalanceEntry>()
            .HasOne<BillingInvoice>()
            .WithMany()
            .HasForeignKey(entry => entry.BillingInvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CustomerBalanceEntry>()
            .HasOne<TenantSubscriptionChange>()
            .WithMany()
            .HasForeignKey(entry => entry.TenantSubscriptionChangeId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TenantSubscriptionChange>()
            .HasOne<TenantSubscription>()
            .WithMany()
            .HasForeignKey(change => change.FromSubscriptionId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TenantSubscriptionChange>()
            .HasOne<TenantSubscription>()
            .WithMany()
            .HasForeignKey(change => change.ToSubscriptionId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TenantSubscriptionChange>()
            .HasOne<BillingPlanVersion>()
            .WithMany()
            .HasForeignKey(change => change.TargetPlanVersionId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TenantSubscriptionChange>()
            .HasOne<BillingPlanPrice>()
            .WithMany()
            .HasForeignKey(change => change.TargetPlanPriceId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TenantSubscriptionChange>()
            .HasOne<BillingInvoice>()
            .WithMany()
            .HasForeignKey(change => change.BillingInvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TenantFeatureOverride>()
            .HasIndex(overrideRow => new { overrideRow.TenantId, overrideRow.ApplicationFeatureId })
            .IsUnique();
        modelBuilder.Entity<TenantFeatureOverride>()
            .HasOne(overrideRow => overrideRow.ApplicationFeature)
            .WithMany()
            .HasForeignKey(overrideRow => overrideRow.ApplicationFeatureId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<UsageCounter>()
            .HasIndex(counter => new { counter.TenantId, counter.FeatureCode, counter.PeriodStart })
            .IsUnique();

        #endregion

        #region Invoices

        modelBuilder.Entity<BillingInvoice>()
            .HasIndex(invoice => invoice.Number)
            .IsUnique();
        // One renewal invoice per cycle; a replaced (Cancelled) one does not count.
        modelBuilder.Entity<BillingInvoice>()
            .HasIndex(invoice => new { invoice.TenantSubscriptionId, invoice.PeriodStart })
            .IsUnique()
            .HasFilter($"\"Kind\" = {(int)InvoiceKind.Renewal} AND \"Status\" <> {(int)InvoiceStatus.Cancelled}");
        modelBuilder.Entity<BillingInvoice>()
            .Property(invoice => invoice.Version)
            .IsRowVersion();
        modelBuilder.Entity<BillingInvoice>().Property(invoice => invoice.Total).HasPrecision(18, 2);
        modelBuilder.Entity<BillingInvoice>()
            .ToTable(table =>
            {
                table.HasCheckConstraint("CK_BillingInvoices_Total", "\"Total\" >= 0");
                table.HasCheckConstraint("CK_BillingInvoices_Period", "\"PeriodEnd\" >= \"PeriodStart\"");
                // An extension moves the due date by at most 7 days.
                table.HasCheckConstraint(
                    "CK_BillingInvoices_DueOn",
                    "\"DueOn\" >= \"OriginalDueOn\" AND \"DueOn\" <= \"OriginalDueOn\" + 7");
                // Plan version, price and gateway are set together; only Manual invoices may have none.
                table.HasCheckConstraint(
                    "CK_BillingInvoices_Plan",
                    "(\"BillingPlanVersionId\" IS NULL) = (\"BillingPlanPriceId\" IS NULL)"
                    + " AND (\"BillingPlanVersionId\" IS NULL) = (\"BillingGatewayId\" IS NULL)"
                    + $" AND (\"BillingPlanVersionId\" IS NOT NULL OR \"Kind\" = {(int)InvoiceKind.Manual})");
            });
        modelBuilder.Entity<BillingInvoice>()
            .HasOne(invoice => invoice.ReplacesInvoice)
            .WithOne()
            .HasForeignKey<BillingInvoice>(invoice => invoice.ReplacesInvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingInvoice>()
            .HasOne<TenantSubscription>()
            .WithMany(subscription => subscription.Invoices)
            .HasForeignKey(invoice => invoice.TenantSubscriptionId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingInvoice>()
            .HasOne<BillingGateway>()
            .WithMany()
            .HasForeignKey(invoice => invoice.BillingGatewayId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingInvoice>()
            .HasOne<BillingPlanVersion>()
            .WithMany()
            .HasForeignKey(invoice => invoice.BillingPlanVersionId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingInvoice>()
            .HasOne<BillingPlanPrice>()
            .WithMany()
            .HasForeignKey(invoice => invoice.BillingPlanPriceId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingInvoice>()
            .HasMany(invoice => invoice.Lines)
            .WithOne()
            .HasForeignKey(line => line.BillingInvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingInvoiceLine>().Property(line => line.UnitAmount).HasPrecision(18, 2);
        modelBuilder.Entity<BillingInvoiceLine>().Property(line => line.LineTotal).HasPrecision(18, 2);
        modelBuilder.Entity<BillingInvoiceLine>()
            .ToTable(table =>
            {
                table.HasCheckConstraint("CK_BillingInvoiceLines_Quantity", "\"Quantity\" > 0");
                table.HasCheckConstraint("CK_BillingInvoiceLines_LineTotal", "\"LineTotal\" = \"Quantity\" * \"UnitAmount\"");
                table.HasCheckConstraint(
                    "CK_BillingInvoiceLines_Credit",
                    $"(\"LineType\" = {(int)InvoiceLineType.Credit}) = (\"UnitAmount\" < 0)");
            });
        modelBuilder.Entity<BillingInvoiceLine>()
            .HasIndex(line => new { line.BillingInvoiceId, line.SortOrder });
        modelBuilder.Entity<BillingInvoiceLine>()
            .HasOne<ProductApplication>()
            .WithMany()
            .HasForeignKey(line => line.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingInvoiceLine>()
            .HasOne<ApplicationFeature>()
            .WithMany()
            .HasForeignKey(line => line.ApplicationFeatureId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingInvoiceLine>()
            .HasOne<TenantFeatureAdjustment>()
            .WithMany()
            .HasForeignKey(line => line.TenantFeatureAdjustmentId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingInvoicePayment>().Property(payment => payment.Amount).HasPrecision(18, 2);
        modelBuilder.Entity<BillingInvoicePayment>()
            .ToTable(table => table.HasCheckConstraint("CK_BillingInvoicePayments_Amount", "\"Amount\" >= 0"));
        modelBuilder.Entity<BillingInvoicePayment>()
            .HasIndex(payment => payment.BillingInvoiceId)
            .IsUnique()
            .HasFilter($"\"Status\" = {(int)PaymentStatus.Succeeded}")
            .HasDatabaseName(SucceededPaymentIndex);
        modelBuilder.Entity<BillingInvoicePayment>()
            .HasIndex(payment => new { payment.BillingGatewayId, payment.ExternalPaymentId })
            .IsUnique()
            .HasFilter("\"ExternalPaymentId\" IS NOT NULL");
        modelBuilder.Entity<BillingInvoicePayment>().Property(payment => payment.ExternalPaymentId).HasMaxLength(200);
        modelBuilder.Entity<BillingInvoicePayment>().Property(payment => payment.Notes).HasMaxLength(2000);
        modelBuilder.Entity<AppFile>(file =>
        {
            file.Property(entity => entity.Path).HasMaxLength(500);
            file.Property(entity => entity.Title).HasMaxLength(255);
            file.Property(entity => entity.ContentType).HasMaxLength(100);
            file.HasIndex(entity => entity.Path).IsUnique();
            file.HasAlternateKey(entity => new { entity.Id, entity.OrganizationId });
            file.HasOne<Organization>()
                .WithMany()
                .HasForeignKey(entity => entity.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
            file.HasQueryFilter(entity => Tenant.IsSet && entity.OrganizationId == Tenant.Id);
        });
        // The organization is part of the key, so a payment can never point to another organization's file.
        modelBuilder.Entity<BillingInvoicePayment>()
            .HasOne(payment => payment.Attachment)
            .WithMany()
            .HasForeignKey(payment => new { payment.AttachmentFileId, payment.TenantId })
            .HasPrincipalKey(file => new { file.Id, file.OrganizationId })
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<InvoiceNumberCounter>()
            .ToTable(table => table.HasCheckConstraint("CK_InvoiceNumberCounters_LastNumber", "\"LastNumber\" >= 0"));
        modelBuilder.Entity<InvoiceDueDateExtension>()
            .HasIndex(extension => new { extension.TenantSubscriptionId, extension.PeriodStart })
            .IsUnique();
        modelBuilder.Entity<InvoiceDueDateExtension>()
            .ToTable(table =>
            {
                table.HasCheckConstraint(
                    "CK_InvoiceDueDateExtensions_Days",
                    "\"NewDueOn\" - \"OldDueOn\" BETWEEN 1 AND 7");
                table.HasCheckConstraint("CK_InvoiceDueDateExtensions_Reason", "btrim(\"Reason\") <> ''");
            });
        modelBuilder.Entity<InvoiceDueDateExtension>().Property(extension => extension.Reason).HasMaxLength(1000);
        modelBuilder.Entity<InvoiceDueDateExtension>()
            .HasOne<BillingInvoice>()
            .WithMany()
            .HasForeignKey(extension => extension.BillingInvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<InvoiceDueDateExtension>()
            .HasOne<TenantSubscription>()
            .WithMany()
            .HasForeignKey(extension => extension.TenantSubscriptionId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingInvoicePayment>()
            .HasOne<BillingInvoice>()
            .WithMany()
            .HasForeignKey(payment => payment.BillingInvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingInvoicePayment>()
            .HasOne<BillingGateway>()
            .WithMany()
            .HasForeignKey(payment => payment.BillingGatewayId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingWebhookEvent>()
            .HasIndex(webhook => new { webhook.GatewayCode, webhook.ExternalEventId })
            .IsUnique();

        #endregion

        #region Emails

        modelBuilder.Entity<EmailOutboxMessage>(email =>
        {
            email.ToTable("EmailOutbox");
            email.Property(message => message.ToEmail).HasMaxLength(320);
            email.Property(message => message.ToName).HasMaxLength(200);
            email.Property(message => message.Subject).HasMaxLength(500);
            // The worker looks for due Pending rows; this index keeps that query cheap as the log grows.
            email.HasIndex(message => new { message.Status, message.NextAttemptAt });
            email.HasOne<BillingInvoice>()
                .WithMany()
                .HasForeignKey(message => message.AttachedInvoiceId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        #endregion

        #region Users

        modelBuilder.Entity<Permission>().HasKey(permission => permission.Name);
        modelBuilder.Entity<Permission>()
            .HasOne(permission => permission.ParentPermission)
            .WithMany(permission => permission.ChildPermissions)
            .HasForeignKey(permission => permission.ParentPermissionName);
        modelBuilder.Entity<User>()
            .HasOne(user => user.Role)
            .WithMany()
            .HasForeignKey(user => user.RoleId);
        modelBuilder.Entity<UserActionToken>(token =>
        {
            token.ToTable("UserActionTokens");
            token.Property(entity => entity.TokenHash).HasMaxLength(64);
            // Using a code looks it up by its hash.
            token.HasIndex(entity => entity.TokenHash).IsUnique();
            // Finding a user's open code of one kind (the latest invitation, for example).
            token.HasIndex(entity => new { entity.UserId, entity.Purpose });
            token.HasOne(entity => entity.User)
                .WithMany(user => user.ActionTokens)
                .HasForeignKey(entity => entity.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<UserApplicationAccount>(account =>
        {
            account.HasOne(entity => entity.User)
                .WithMany()
                .HasForeignKey(entity => entity.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            account.HasOne(entity => entity.Application)
                .WithMany()
                .HasForeignKey(entity => entity.ApplicationId)
                .OnDelete(DeleteBehavior.Restrict);
            account.HasOne<Organization>()
                .WithMany()
                .HasForeignKey(entity => entity.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
            account.Property(entity => entity.ExternalUserId).HasMaxLength(100);
            account.HasIndex(entity => new { entity.UserId, entity.OrganizationId, entity.ApplicationId }).IsUnique();
            account.HasIndex(entity => new { entity.OrganizationId, entity.ApplicationId, entity.ExternalUserId }).IsUnique();
            account.ToTable(table => table.HasCheckConstraint(
                "CK_UserApplicationAccounts_ExternalUserId", "length(\"ExternalUserId\") > 0"));
        });
        modelBuilder.Entity<User>(user =>
        {
            // One account per email across every portal and status, ignoring case. EF cannot index lower("Email")
            // directly, so a database-generated shadow column holds it (not on the User class) and carries the unique
            // index. UserRepository.TryAddAsync recognises a violation by the index name.
            user.Property<string>(UserEmailLower)
                .HasComputedColumnSql("lower(\"Email\")", stored: true);
            user.HasIndex(UserEmailLower)
                .IsUnique()
                .HasDatabaseName(UserEmailIndex);
        });
        modelBuilder.Entity<Role>(role =>
        {
            role.HasMany(entity => entity.RolePermissions)
                .WithOne(permission => permission.Role)
                .HasForeignKey(permission => permission.RoleId)
                .OnDelete(DeleteBehavior.Cascade);
            // Role names are unique within a portal's shared roles, ignoring case (same shadow-column approach as emails).
            role.Property<string>(RoleNameLower)
                .HasComputedColumnSql("lower(\"Name\")", stored: true);
            role.HasIndex(nameof(Role.Portal), RoleNameLower)
                .IsUnique()
                .HasFilter("\"TenantId\" IS NULL AND \"ServiceId\" IS NULL")
                .HasDatabaseName(RoleNameIndex);
        });
        modelBuilder.Entity<RolePermission>()
            .HasOne(permission => permission.Permission)
            .WithMany()
            .HasForeignKey(permission => permission.PermissionName);
        modelBuilder.Entity<UserLoginToken>()
            .HasOne(token => token.User)
            .WithMany()
            .HasForeignKey(token => token.UserId);
        modelBuilder.Entity<UserLoginHistory>()
            .HasOne(history => history.User)
            .WithMany()
            .HasForeignKey(history => history.UserId);

        #endregion

        var applyFilter = typeof(AppDbContext).GetMethod(nameof(ApplyFilter), BindingFlags.Instance | BindingFlags.NonPublic)!;
        foreach (var entityType in modelBuilder.Model.GetEntityTypes().ToList())
            applyFilter.MakeGenericMethod(entityType.ClrType).Invoke(this, [modelBuilder]);
    }

    public override int SaveChanges()
    {
        RefuseFinancialRecordDeletes();
        SetTenant();
        SetAuditFields();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        RefuseFinancialRecordDeletes();
        SetTenant();
        SetAuditFields();
        return base.SaveChangesAsync(cancellationToken);
    }

    // Every snapshot foreign key includes the subscription and tenant, so a row can never point to another subscription's row.
    private static void ConfigureSubscriptionSnapshot(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TenantSubscription>()
            .HasAlternateKey(subscription => new { subscription.Id, subscription.TenantId });

        modelBuilder.Entity<SubscriptionPlanPrice>(price =>
        {
            price.HasAlternateKey(entity => new { entity.Id, entity.TenantSubscriptionId, entity.TenantId });
            price.HasIndex(entity => entity.TenantSubscriptionId).IsUnique();
            price.Property(entity => entity.Amount).HasPrecision(18, 2);
            price.ToTable(table => table.HasCheckConstraint("CK_SubscriptionPlanPrices_Amount", "\"Amount\" >= 0"));
            price.HasOne(entity => entity.Subscription)
                .WithOne(subscription => subscription.PlanPrice)
                .HasForeignKey<SubscriptionPlanPrice>(entity => new { entity.TenantSubscriptionId, entity.TenantId })
                .HasPrincipalKey<TenantSubscription>(subscription => new { subscription.Id, subscription.TenantId })
                .OnDelete(DeleteBehavior.Restrict);
            price.HasOne(entity => entity.Region)
                .WithMany()
                .HasForeignKey(entity => entity.BillingRegionId)
                .OnDelete(DeleteBehavior.Restrict);
            price.HasOne(entity => entity.Gateway)
                .WithMany()
                .HasForeignKey(entity => entity.BillingGatewayId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SubscriptionPlanApplication>(planApplication =>
        {
            planApplication.HasAlternateKey(entity => new { entity.Id, entity.TenantSubscriptionId, entity.TenantId, entity.ApplicationId });
            planApplication.HasIndex(entity => new { entity.TenantSubscriptionId, entity.ApplicationId }).IsUnique();
            planApplication.HasOne(entity => entity.Subscription)
                .WithMany(subscription => subscription.PlanApplications)
                .HasForeignKey(entity => new { entity.TenantSubscriptionId, entity.TenantId })
                .HasPrincipalKey(subscription => new { subscription.Id, subscription.TenantId })
                .OnDelete(DeleteBehavior.Restrict);
            planApplication.HasOne(entity => entity.Application)
                .WithMany()
                .HasForeignKey(entity => entity.ApplicationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SubscriptionPlanFeature>(feature =>
        {
            feature.HasAlternateKey(entity => new { entity.Id, entity.TenantSubscriptionId, entity.TenantId });
            feature.HasIndex(entity => new { entity.TenantSubscriptionId, entity.ApplicationFeatureId }).IsUnique();
            feature.ToTable(table =>
            {
                table.HasCheckConstraint("CK_SubscriptionPlanFeatures_Quantity", "\"Quantity\" IS NULL OR \"Quantity\" >= 0");
                table.HasCheckConstraint("CK_SubscriptionPlanFeatures_AdditionalQuantityStep", "\"AdditionalQuantityStep\" >= 1");
                table.HasCheckConstraint(
                    "CK_SubscriptionPlanFeatures_MaxAdditionalQuantity",
                    "\"MaxAdditionalQuantity\" >= 0 AND \"MaxAdditionalQuantity\" % \"AdditionalQuantityStep\" = 0");
                // A feature not in the plan cannot sell extras.
                table.HasCheckConstraint("CK_SubscriptionPlanFeatures_DisabledNoExtras", "\"IsEnabled\" OR \"MaxAdditionalQuantity\" = 0");
                table.HasCheckConstraint(
                    "CK_SubscriptionPlanFeatures_Unlimited",
                    "NOT \"IsUnlimited\" OR (\"Quantity\" IS NULL AND \"MaxAdditionalQuantity\" = 0)");
            });
            feature.HasOne(entity => entity.PlanApplication)
                .WithMany(planApplication => planApplication.Features)
                .HasForeignKey(entity => new { entity.SubscriptionPlanApplicationId, entity.TenantSubscriptionId, entity.TenantId, entity.ApplicationId })
                .HasPrincipalKey(planApplication => new { planApplication.Id, planApplication.TenantSubscriptionId, planApplication.TenantId, planApplication.ApplicationId })
                .OnDelete(DeleteBehavior.Restrict);
            feature.HasOne(entity => entity.ApplicationFeature)
                .WithMany()
                .HasForeignKey(entity => new { entity.ApplicationFeatureId, entity.ApplicationId })
                .HasPrincipalKey(applicationFeature => new { applicationFeature.Id, applicationFeature.ApplicationId })
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SubscriptionPlanPriceFeatureExtra>(extra =>
        {
            extra.HasIndex(entity => entity.SubscriptionPlanFeatureId).IsUnique();
            extra.Property(entity => entity.ExtraUnitAmount).HasPrecision(18, 2);
            extra.ToTable(table => table.HasCheckConstraint("CK_SubscriptionPlanPriceFeatureExtras_Amount", "\"ExtraUnitAmount\" >= 0"));
            extra.HasOne(entity => entity.Price)
                .WithMany(price => price.FeatureExtras)
                .HasForeignKey(entity => new { entity.SubscriptionPlanPriceId, entity.TenantSubscriptionId, entity.TenantId })
                .HasPrincipalKey(price => new { price.Id, price.TenantSubscriptionId, price.TenantId })
                .OnDelete(DeleteBehavior.Restrict);
            extra.HasOne(entity => entity.Feature)
                .WithMany()
                .HasForeignKey(entity => new { entity.SubscriptionPlanFeatureId, entity.TenantSubscriptionId, entity.TenantId })
                .HasPrincipalKey(feature => new { feature.Id, feature.TenantSubscriptionId, feature.TenantId })
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private void RefuseFinancialRecordDeletes()
    {
        var deleted = ChangeTracker.Entries<IFinancialRecord>()
            .FirstOrDefault(entry => entry.State == EntityState.Deleted);
        if (deleted is not null)
            throw new InvalidOperationException(
                $"{deleted.Entity.GetType().Name} is a financial record and is never deleted; change its status instead.");
    }

    private void ApplyFilter<TEntity>(ModelBuilder modelBuilder) where TEntity : class
    {
        var isTenant = typeof(ITenant).IsAssignableFrom(typeof(TEntity));
        var isSoftDelete = typeof(ISoftDelete).IsAssignableFrom(typeof(TEntity));
        if (!isTenant && !isSoftDelete)
            return;

        if (isTenant && isSoftDelete)
        {
            modelBuilder.Entity<TEntity>().HasQueryFilter(entity =>
                Tenant.IsSet
                && EF.Property<Guid>(entity, nameof(ITenant.TenantId)) == Tenant.Id
                && EF.Property<DateTime?>(entity, nameof(ISoftDelete.DeletedAt)) == null);
            return;
        }

        if (isTenant)
        {
            modelBuilder.Entity<TEntity>().HasQueryFilter(entity =>
                Tenant.IsSet && EF.Property<Guid>(entity, nameof(ITenant.TenantId)) == Tenant.Id);
            return;
        }

        modelBuilder.Entity<TEntity>().HasQueryFilter(entity =>
            EF.Property<DateTime?>(entity, nameof(ISoftDelete.DeletedAt)) == null);
    }

    private void SetTenant()
    {
        if (!Tenant.IsSet)
            return;

        foreach (var entry in ChangeTracker.Entries().Where(entry => entry.State == EntityState.Added))
        {
            var property = entry.Entity.GetType().GetProperty(nameof(ITenant.TenantId));
            if (property == null || property.PropertyType != typeof(Guid) || property.GetValue(entry.Entity) is not Guid current || current != Guid.Empty)
                continue;

            property.SetValue(entry.Entity, Tenant.Id);
        }
    }

    private void SetAuditFields()
    {
        var utcNow = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries().Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            if (entry.State == EntityState.Added)
            {
                SetProperty(entry.Entity, "CreatedAt", utcNow);
                if (_currentUserId != Guid.Empty && entry.Entity is ILogCreated)
                    SetProperty(entry.Entity, "CreatedBy", _currentUserId);
            }
            else if (entry.Entity is ILogUpdated)
            {
                SetProperty(entry.Entity, "UpdatedAt", utcNow);
                SetProperty(entry.Entity, "UpdatedBy", _currentUserId == Guid.Empty ? null : _currentUserId);
            }
        }
    }

    private static void SetProperty(object entity, string propertyName, object? value)
    {
        var property = entity.GetType().GetProperty(propertyName);
        if (property != null && property.CanWrite)
            property.SetValue(entity, value);
    }
}
