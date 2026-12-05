using Billing.Application.Common;
using Billing.Core.Domain.Common;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Core.Domain.Entities.Emails;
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

    #endregion

    #region Organizations

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<OrganizationDetail> OrganizationDetails => Set<OrganizationDetail>();
    public DbSet<OrganizationSettings> OrganizationSettings => Set<OrganizationSettings>();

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

    public DbSet<BillingFeature> BillingFeatures => Set<BillingFeature>();
    public DbSet<BillingPlan> BillingPlans => Set<BillingPlan>();
    public DbSet<BillingPlanVersion> BillingPlanVersions => Set<BillingPlanVersion>();
    public DbSet<BillingPlanFeature> BillingPlanFeatures => Set<BillingPlanFeature>();
    public DbSet<BillingPlanPrice> BillingPlanPrices => Set<BillingPlanPrice>();
    public DbSet<BillingPlanPriceGateway> BillingPlanPriceGateways => Set<BillingPlanPriceGateway>();
    public DbSet<BillingPlanPriceFeatureExtra> BillingPlanPriceFeatureExtras => Set<BillingPlanPriceFeatureExtra>();

    #endregion

    #region Presentation

    public DbSet<BillingPlanPresentation> BillingPlanPresentations => Set<BillingPlanPresentation>();
    public DbSet<BillingPlanPresentationSection> BillingPlanPresentationSections => Set<BillingPlanPresentationSection>();
    public DbSet<BillingPlanPresentationItem> BillingPlanPresentationItems => Set<BillingPlanPresentationItem>();

    #endregion

    #region Subscriptions

    public DbSet<TenantSubscription> TenantSubscriptions => Set<TenantSubscription>();
    public DbSet<TenantFeatureAdjustment> TenantFeatureAdjustments => Set<TenantFeatureAdjustment>();
    public DbSet<TenantSubscriptionChange> TenantSubscriptionChanges => Set<TenantSubscriptionChange>();
    public DbSet<TenantFeatureOverride> TenantFeatureOverrides => Set<TenantFeatureOverride>();
    public DbSet<UsageCounter> UsageCounters => Set<UsageCounter>();

    #endregion

    #region Invoices

    public DbSet<BillingInvoice> BillingInvoices => Set<BillingInvoice>();
    public DbSet<BillingInvoiceLine> BillingInvoiceLines => Set<BillingInvoiceLine>();
    public DbSet<BillingPayment> BillingPayments => Set<BillingPayment>();
    public DbSet<BillingWebhookEvent> BillingWebhookEvents => Set<BillingWebhookEvent>();

    #endregion

    #region Emails

    public DbSet<EmailOutboxMessage> EmailOutboxMessages => Set<EmailOutboxMessage>();

    #endregion

    #region Users

    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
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
            .WithMany()
            .HasForeignKey(feature => feature.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);

        #endregion

        #region Organizations

        modelBuilder.Entity<Organization>()
            .HasIndex(organization => organization.Slug)
            .IsUnique();
        modelBuilder.Entity<Organization>()
            .HasIndex(organization => organization.SuitesOrganizationId)
            .IsUnique()
            .HasFilter("\"SuitesOrganizationId\" IS NOT NULL");
        modelBuilder.Entity<Organization>()
            .HasIndex(organization => organization.TimeLinksOrganizationId)
            .IsUnique()
            .HasFilter("\"TimeLinksOrganizationId\" IS NOT NULL");
        modelBuilder.Entity<Organization>()
            .HasIndex(organization => organization.MattermostOrganizationId)
            .IsUnique()
            .HasFilter("\"MattermostOrganizationId\" IS NOT NULL");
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
            .HasOne(detail => detail.BillingCountry)
            .WithMany()
            .HasForeignKey(detail => detail.BillingCountryId)
            .OnDelete(DeleteBehavior.SetNull);

        #endregion

        #region Regions

        modelBuilder.Entity<BillingRegion>()
            .HasIndex(region => region.Code)
            .IsUnique();
        modelBuilder.Entity<BillingRegion>()
            .HasMany(region => region.Countries)
            .WithOne()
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
        modelBuilder.Entity<BillingCountry>().Property(country => country.Code).HasMaxLength(2);
        modelBuilder.Entity<BillingCountry>().Property(country => country.Name).HasMaxLength(100);
        modelBuilder.Entity<BillingCountry>().Property(country => country.CountryCode).HasMaxLength(2);
        modelBuilder.Entity<BillingCountry>()
            .HasOne(country => country.Country)
            .WithMany()
            .HasForeignKey(country => country.CountryCode)
            .IsRequired(false);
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

        modelBuilder.Entity<BillingFeature>()
            .HasIndex(feature => feature.Code)
            .IsUnique();
        modelBuilder.Entity<BillingPlan>()
            .HasIndex(plan => plan.Code)
            .IsUnique();
        modelBuilder.Entity<BillingPlan>()
            .HasMany(plan => plan.Versions)
            .WithOne(version => version.Plan)
            .HasForeignKey(version => version.BillingPlanId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BillingPlanVersion>()
            .HasIndex(version => new { version.BillingPlanId, version.VersionNumber })
            .IsUnique();
        modelBuilder.Entity<BillingPlanVersion>()
            .HasIndex(version => version.BillingPlanId)
            .IsUnique()
            .HasFilter("\"IsCurrent\" = TRUE");
        modelBuilder.Entity<BillingPlanVersion>()
            .Property(version => version.RowVersion)
            .IsConcurrencyToken();
        modelBuilder.Entity<BillingPlanVersion>()
            .HasOne(version => version.ReplacedVersion)
            .WithMany()
            .HasForeignKey(version => version.ReplacedVersionId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingPlanVersion>()
            .HasMany(version => version.Features)
            .WithOne(feature => feature.Version)
            .HasForeignKey(feature => feature.BillingPlanVersionId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BillingPlanVersion>()
            .HasMany(version => version.Prices)
            .WithOne(price => price.Version)
            .HasForeignKey(price => price.BillingPlanVersionId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BillingPlanFeature>()
            .HasIndex(feature => new { feature.BillingPlanVersionId, feature.ApplicationFeatureId })
            .IsUnique();
        modelBuilder.Entity<BillingPlanFeature>()
            .HasOne(feature => feature.ApplicationFeature)
            .WithMany()
            .HasForeignKey(feature => feature.ApplicationFeatureId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingPlanFeature>()
            .Property(feature => feature.ExtraUnitAmount)
            .HasPrecision(18, 2);
        modelBuilder.Entity<BillingPlanPrice>()
            .HasIndex(price => new { price.BillingPlanVersionId, price.BillingRegionId, price.Interval })
            .IsUnique()
            .HasFilter("\"IsActive\" = TRUE");
        modelBuilder.Entity<BillingPlanPrice>()
            .Property(price => price.Amount)
            .HasPrecision(18, 2);
        modelBuilder.Entity<BillingPlanPrice>()
            .Property(price => price.ExtraSeatAmount)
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
            .HasMany(price => price.Gateways)
            .WithOne(gateway => gateway.Price)
            .HasForeignKey(gateway => gateway.BillingPlanPriceId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BillingPlanPriceGateway>()
            .HasIndex(gateway => new { gateway.BillingPlanPriceId, gateway.BillingGatewayId })
            .IsUnique();
        modelBuilder.Entity<BillingPlanPriceGateway>()
            .HasOne(gateway => gateway.Gateway)
            .WithMany()
            .HasForeignKey(gateway => gateway.BillingGatewayId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingPlanPriceFeatureExtra>()
            .HasIndex(extra => new { extra.BillingPlanPriceId, extra.BillingFeatureId })
            .IsUnique();
        modelBuilder.Entity<BillingPlanPriceFeatureExtra>()
            .Property(extra => extra.ExtraUnitAmount)
            .HasPrecision(18, 2);
        modelBuilder.Entity<BillingPlanPriceFeatureExtra>()
            .HasOne<BillingPlanPrice>()
            .WithMany()
            .HasForeignKey(extra => extra.BillingPlanPriceId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BillingPlanPriceFeatureExtra>()
            .HasOne<BillingFeature>()
            .WithMany()
            .HasForeignKey(extra => extra.BillingFeatureId)
            .OnDelete(DeleteBehavior.Restrict);

        #endregion

        #region Presentation

        modelBuilder.Entity<BillingPlanPresentation>()
            .Property(presentation => presentation.RowVersion)
            .IsConcurrencyToken();
        modelBuilder.Entity<BillingPlanPresentation>()
            .HasOne(presentation => presentation.BillingPlanVersion)
            .WithMany(version => version.Presentations)
            .HasForeignKey(presentation => presentation.BillingPlanVersionId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BillingPlanPresentation>()
            .HasOne(presentation => presentation.Application)
            .WithMany()
            .HasForeignKey(presentation => presentation.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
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
            .Property(subscription => subscription.RowVersion)
            .IsConcurrencyToken();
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
            .HasOne(subscription => subscription.BillingCountry)
            .WithMany()
            .HasForeignKey(subscription => subscription.BillingCountryId)
            .OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<TenantSubscription>()
            .HasOne(subscription => subscription.ReplacedSubscription)
            .WithMany()
            .HasForeignKey(subscription => subscription.ReplacedSubscriptionId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TenantFeatureAdjustment>()
            .HasIndex(adjustment => new { adjustment.TenantSubscriptionId, adjustment.BillingFeatureId, adjustment.Status });
        modelBuilder.Entity<TenantFeatureAdjustment>()
            .Property(adjustment => adjustment.RowVersion)
            .IsConcurrencyToken();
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
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<TenantFeatureAdjustment>()
            .HasOne(adjustment => adjustment.Feature)
            .WithMany()
            .HasForeignKey(adjustment => adjustment.BillingFeatureId)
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
            .HasIndex(change => new { change.TenantId, change.Status });
        modelBuilder.Entity<TenantSubscriptionChange>()
            .Property(change => change.RowVersion)
            .IsConcurrencyToken();
        modelBuilder.Entity<TenantSubscriptionChange>()
            .Property(change => change.CurrentPlanPriceSnapshot)
            .HasPrecision(18, 2);
        modelBuilder.Entity<TenantSubscriptionChange>()
            .Property(change => change.NewPlanPriceSnapshot)
            .HasPrecision(18, 2);
        modelBuilder.Entity<TenantSubscriptionChange>()
            .Property(change => change.UnusedCredit)
            .HasPrecision(18, 2);
        modelBuilder.Entity<TenantSubscriptionChange>()
            .Property(change => change.NewPlanProratedAmount)
            .HasPrecision(18, 2);
        modelBuilder.Entity<TenantSubscriptionChange>()
            .Property(change => change.AmountPayable)
            .HasPrecision(18, 2);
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
            .HasIndex(overrideRow => new { overrideRow.TenantId, overrideRow.BillingFeatureId })
            .IsUnique();
        modelBuilder.Entity<TenantFeatureOverride>()
            .HasOne(overrideRow => overrideRow.BillingFeature)
            .WithMany()
            .HasForeignKey(overrideRow => overrideRow.BillingFeatureId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<UsageCounter>()
            .HasIndex(counter => new { counter.TenantId, counter.FeatureCode, counter.PeriodStart })
            .IsUnique();

        #endregion

        #region Invoices

        modelBuilder.Entity<BillingInvoice>()
            .HasIndex(invoice => invoice.Number)
            .IsUnique();
        modelBuilder.Entity<BillingInvoice>()
            .Property(invoice => invoice.RowVersion)
            .IsConcurrencyToken();
        modelBuilder.Entity<BillingInvoice>().Property(invoice => invoice.BaseAmount).HasPrecision(18, 2);
        modelBuilder.Entity<BillingInvoice>().Property(invoice => invoice.ExtraSeatAmountSnapshot).HasPrecision(18, 2);
        modelBuilder.Entity<BillingInvoice>().Property(invoice => invoice.Subtotal).HasPrecision(18, 2);
        modelBuilder.Entity<BillingInvoice>().Property(invoice => invoice.TaxAmount).HasPrecision(18, 2);
        modelBuilder.Entity<BillingInvoice>().Property(invoice => invoice.Total).HasPrecision(18, 2);
        modelBuilder.Entity<BillingInvoice>()
            .HasOne<TenantSubscription>()
            .WithMany(subscription => subscription.Invoices)
            .HasForeignKey(invoice => invoice.TenantSubscriptionId)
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
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BillingInvoiceLine>().Property(line => line.UnitAmount).HasPrecision(18, 2);
        modelBuilder.Entity<BillingInvoiceLine>().Property(line => line.LineTotal).HasPrecision(18, 2);
        modelBuilder.Entity<BillingInvoiceLine>()
            .HasOne<TenantFeatureAdjustment>()
            .WithMany()
            .HasForeignKey(line => line.TenantFeatureAdjustmentId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BillingPayment>().Property(payment => payment.Amount).HasPrecision(18, 2);
        modelBuilder.Entity<BillingPayment>()
            .HasOne<BillingInvoice>()
            .WithMany()
            .HasForeignKey(payment => payment.BillingInvoiceId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BillingPayment>()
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
        modelBuilder.Entity<Role>()
            .HasMany(role => role.RolePermissions)
            .WithOne(permission => permission.Role)
            .HasForeignKey(permission => permission.RoleId);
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
        SetTenant();
        SetAuditFields();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SetTenant();
        SetAuditFields();
        return base.SaveChangesAsync(cancellationToken);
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
