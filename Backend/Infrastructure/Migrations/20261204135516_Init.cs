using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Applications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Applications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BillingFeatures",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    UnitLabel = table.Column<string>(type: "text", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingFeatures", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BillingGateways",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    SupportsSeats = table.Column<bool>(type: "boolean", nullable: false),
                    IsMerchantOfRecord = table.Column<bool>(type: "boolean", nullable: false),
                    SupportsSubscriptions = table.Column<bool>(type: "boolean", nullable: false),
                    IsCash = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingGateways", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BillingPlans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    IsPublic = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingPlans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BillingRegions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Currency = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    IsDefault = table.Column<bool>(type: "boolean", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingRegions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BillingWebhookEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GatewayCode = table.Column<string>(type: "text", nullable: false),
                    ExternalEventId = table.Column<string>(type: "text", nullable: false),
                    EventType = table.Column<string>(type: "text", nullable: false),
                    BillingInvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReceivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ProcessedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingWebhookEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Countries",
                columns: table => new
                {
                    Code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Countries", x => x.Code);
                });

            migrationBuilder.CreateTable(
                name: "Organizations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Slug = table.Column<string>(type: "text", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SuitesOrganizationId = table.Column<Guid>(type: "uuid", nullable: true),
                    TimeLinksOrganizationId = table.Column<Guid>(type: "uuid", nullable: true),
                    MattermostOrganizationId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Organizations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Permissions",
                columns: table => new
                {
                    Name = table.Column<string>(type: "text", nullable: false),
                    DisplayName = table.Column<string>(type: "text", nullable: false),
                    ShortName = table.Column<string>(type: "text", nullable: false),
                    GroupName = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    PermissionType = table.Column<int>(type: "integer", nullable: false),
                    Group = table.Column<int>(type: "integer", nullable: false),
                    Portal = table.Column<int>(type: "integer", nullable: false),
                    ParentPermissionName = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Permissions", x => x.Name);
                    table.ForeignKey(
                        name: "FK_Permissions_Permissions_ParentPermissionName",
                        column: x => x.ParentPermissionName,
                        principalTable: "Permissions",
                        principalColumn: "Name");
                });

            migrationBuilder.CreateTable(
                name: "Roles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                    ServiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    Portal = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    DefaultLoginPage = table.Column<string>(type: "text", nullable: false),
                    HaveCustomPermissions = table.Column<bool>(type: "boolean", nullable: false),
                    IsSuper = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UsageCounters",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    FeatureCode = table.Column<string>(type: "text", nullable: false),
                    PeriodStart = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PeriodEnd = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Used = table.Column<decimal>(type: "numeric", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UsageCounters", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ApplicationFeatures",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    UnitLabel = table.Column<string>(type: "text", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationFeatures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplicationFeatures_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantFeatureOverrides",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingFeatureId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExtraQuantity = table.Column<int>(type: "integer", nullable: false),
                    EndsAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantFeatureOverrides", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantFeatureOverrides_BillingFeatures_BillingFeatureId",
                        column: x => x.BillingFeatureId,
                        principalTable: "BillingFeatures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BillingPlanVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingPlanId = table.Column<Guid>(type: "uuid", nullable: false),
                    VersionNumber = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    IsCurrent = table.Column<bool>(type: "boolean", nullable: false),
                    SeatBillingModel = table.Column<int>(type: "integer", nullable: false),
                    IncludedSeats = table.Column<int>(type: "integer", nullable: false),
                    MinimumSeats = table.Column<int>(type: "integer", nullable: false),
                    AdditionalSeats = table.Column<int>(type: "integer", nullable: true),
                    TrialDays = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReplacedVersionId = table.Column<Guid>(type: "uuid", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingPlanVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingPlanVersions_BillingPlanVersions_ReplacedVersionId",
                        column: x => x.ReplacedVersionId,
                        principalTable: "BillingPlanVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingPlanVersions_BillingPlans_BillingPlanId",
                        column: x => x.BillingPlanId,
                        principalTable: "BillingPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BillingRegionGateways",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingRegionId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingGatewayId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingRegionGateways", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingRegionGateways_BillingGateways_BillingGatewayId",
                        column: x => x.BillingGatewayId,
                        principalTable: "BillingGateways",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingRegionGateways_BillingRegions_BillingRegionId",
                        column: x => x.BillingRegionId,
                        principalTable: "BillingRegions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BillingCountries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingRegionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CountryCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingCountries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingCountries_BillingRegions_BillingRegionId",
                        column: x => x.BillingRegionId,
                        principalTable: "BillingRegions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingCountries_Countries_CountryCode",
                        column: x => x.CountryCode,
                        principalTable: "Countries",
                        principalColumn: "Code");
                });

            migrationBuilder.CreateTable(
                name: "OrganizationSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    DefaultCurrency = table.Column<int>(type: "integer", nullable: false),
                    TimeZone = table.Column<string>(type: "text", nullable: false),
                    DateFormat = table.Column<string>(type: "text", nullable: false),
                    TimeFormat = table.Column<string>(type: "text", nullable: false),
                    DateTimeFormat = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrganizationSettings_Organizations_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RolePermissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                    ServiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    PermissionName = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RolePermissions_Permissions_PermissionName",
                        column: x => x.PermissionName,
                        principalTable: "Permissions",
                        principalColumn: "Name",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RolePermissions_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Portal = table.Column<int>(type: "integer", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                    ServiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    Email = table.Column<string>(type: "text", nullable: false),
                    UserName = table.Column<string>(type: "text", nullable: false),
                    PasswordHash = table.Column<string>(type: "text", nullable: false),
                    PhoneNumber = table.Column<string>(type: "text", nullable: false),
                    EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: false),
                    FirstName = table.Column<string>(type: "text", nullable: false),
                    LastName = table.Column<string>(type: "text", nullable: false),
                    Color = table.Column<string>(type: "text", nullable: false),
                    Avatar = table.Column<string>(type: "text", nullable: false),
                    TimeZone = table.Column<string>(type: "text", nullable: false),
                    LastLogin = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: true),
                    AuthStatus = table.Column<int>(type: "integer", nullable: false),
                    IsSuper = table.Column<bool>(type: "boolean", nullable: false),
                    InvitationCode = table.Column<string>(type: "text", nullable: true),
                    ForgotPasswordOTP = table.Column<string>(type: "text", nullable: true),
                    ChangeEmailOTP = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Users_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "BillingPlanFeatures",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingPlanVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationFeatureId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: true),
                    IsAdjustable = table.Column<bool>(type: "boolean", nullable: false),
                    ExtraUnitAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingPlanFeatures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingPlanFeatures_ApplicationFeatures_ApplicationFeatureId",
                        column: x => x.ApplicationFeatureId,
                        principalTable: "ApplicationFeatures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingPlanFeatures_BillingPlanVersions_BillingPlanVersionId",
                        column: x => x.BillingPlanVersionId,
                        principalTable: "BillingPlanVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BillingPlanPresentations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingPlanVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: true),
                    SchemaVersion = table.Column<int>(type: "integer", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingPlanPresentations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingPlanPresentations_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingPlanPresentations_BillingPlanVersions_BillingPlanVer~",
                        column: x => x.BillingPlanVersionId,
                        principalTable: "BillingPlanVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BillingPlanPrices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingPlanVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingRegionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Interval = table.Column<int>(type: "integer", nullable: false),
                    Currency = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ExtraSeatAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    IsFeatured = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DeactivatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReplacedPriceId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingPlanPrices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingPlanPrices_BillingPlanPrices_ReplacedPriceId",
                        column: x => x.ReplacedPriceId,
                        principalTable: "BillingPlanPrices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingPlanPrices_BillingPlanVersions_BillingPlanVersionId",
                        column: x => x.BillingPlanVersionId,
                        principalTable: "BillingPlanVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BillingPlanPrices_BillingRegions_BillingRegionId",
                        column: x => x.BillingRegionId,
                        principalTable: "BillingRegions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrganizationDetails",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    LegalName = table.Column<string>(type: "text", nullable: false),
                    RegistrationNumber = table.Column<string>(type: "text", nullable: false),
                    Email = table.Column<string>(type: "text", nullable: false),
                    PhoneNumber = table.Column<string>(type: "text", nullable: false),
                    Website = table.Column<string>(type: "text", nullable: false),
                    BillingCountryId = table.Column<Guid>(type: "uuid", nullable: true),
                    LogoUrl = table.Column<string>(type: "text", nullable: false),
                    DefaultLanguage = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationDetails", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrganizationDetails_BillingCountries_BillingCountryId",
                        column: x => x.BillingCountryId,
                        principalTable: "BillingCountries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_OrganizationDetails_Organizations_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrganizationDetails_Users_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "UserLoginHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    LoginTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LogoutTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsFailedLogin = table.Column<bool>(type: "boolean", nullable: false),
                    IPAddress = table.Column<string>(type: "text", nullable: false),
                    Region = table.Column<string>(type: "text", nullable: false),
                    BrowserDetails = table.Column<string>(type: "text", nullable: false),
                    UserAgent = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserLoginHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserLoginHistories_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserLoginTokens",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    LoginAccessToken = table.Column<string>(type: "text", nullable: false),
                    Interface = table.Column<int>(type: "integer", nullable: false),
                    ExpiryInDays = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserLoginTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserLoginTokens_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BillingPlanPresentationSections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PresentationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: true),
                    Description = table.Column<string>(type: "text", nullable: true),
                    LayoutType = table.Column<int>(type: "integer", nullable: false),
                    Configuration = table.Column<string>(type: "jsonb", nullable: false),
                    IsVisible = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingPlanPresentationSections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingPlanPresentationSections_BillingPlanPresentations_Pr~",
                        column: x => x.PresentationId,
                        principalTable: "BillingPlanPresentations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BillingPlanPriceFeatureExtras",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingPlanPriceId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingFeatureId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExtraUnitAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingPlanPriceFeatureExtras", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingPlanPriceFeatureExtras_BillingFeatures_BillingFeatur~",
                        column: x => x.BillingFeatureId,
                        principalTable: "BillingFeatures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingPlanPriceFeatureExtras_BillingPlanPrices_BillingPlan~",
                        column: x => x.BillingPlanPriceId,
                        principalTable: "BillingPlanPrices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BillingPlanPriceGateways",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingPlanPriceId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingGatewayId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingPlanPriceGateways", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingPlanPriceGateways_BillingGateways_BillingGatewayId",
                        column: x => x.BillingGatewayId,
                        principalTable: "BillingGateways",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingPlanPriceGateways_BillingPlanPrices_BillingPlanPrice~",
                        column: x => x.BillingPlanPriceId,
                        principalTable: "BillingPlanPrices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantSubscriptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingPlanVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingPlanPriceId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingCountryId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsCurrent = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    BilledSeats = table.Column<int>(type: "integer", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CurrentPeriodStart = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CurrentPeriodEnd = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TrialEndsAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CanceledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CancelAtPeriodEnd = table.Column<bool>(type: "boolean", nullable: false),
                    ReplacedSubscriptionId = table.Column<Guid>(type: "uuid", nullable: true),
                    ExternalCustomerId = table.Column<string>(type: "text", nullable: true),
                    ExternalSubscriptionId = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantSubscriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantSubscriptions_BillingCountries_BillingCountryId",
                        column: x => x.BillingCountryId,
                        principalTable: "BillingCountries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TenantSubscriptions_BillingPlanPrices_BillingPlanPriceId",
                        column: x => x.BillingPlanPriceId,
                        principalTable: "BillingPlanPrices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantSubscriptions_BillingPlanVersions_BillingPlanVersionId",
                        column: x => x.BillingPlanVersionId,
                        principalTable: "BillingPlanVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantSubscriptions_TenantSubscriptions_ReplacedSubscriptio~",
                        column: x => x.ReplacedSubscriptionId,
                        principalTable: "TenantSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BillingPlanPresentationItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SectionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParentItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    ApplicationFeatureId = table.Column<Guid>(type: "uuid", nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    ContentType = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: true),
                    Description = table.Column<string>(type: "text", nullable: true),
                    Configuration = table.Column<string>(type: "jsonb", nullable: false),
                    IsHighlighted = table.Column<bool>(type: "boolean", nullable: false),
                    IsVisible = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingPlanPresentationItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingPlanPresentationItems_ApplicationFeatures_Applicatio~",
                        column: x => x.ApplicationFeatureId,
                        principalTable: "ApplicationFeatures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_BillingPlanPresentationItems_BillingPlanPresentationItems_P~",
                        column: x => x.ParentItemId,
                        principalTable: "BillingPlanPresentationItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingPlanPresentationItems_BillingPlanPresentationSection~",
                        column: x => x.SectionId,
                        principalTable: "BillingPlanPresentationSections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BillingInvoices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantSubscriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingPlanVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingPlanPriceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "text", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Currency = table.Column<int>(type: "integer", nullable: false),
                    PlanNameSnapshot = table.Column<string>(type: "text", nullable: false),
                    VersionNumberSnapshot = table.Column<int>(type: "integer", nullable: false),
                    RegionCodeSnapshot = table.Column<string>(type: "text", nullable: false),
                    IntervalSnapshot = table.Column<int>(type: "integer", nullable: false),
                    SeatBillingModelSnapshot = table.Column<int>(type: "integer", nullable: false),
                    BilledSeatsSnapshot = table.Column<int>(type: "integer", nullable: false),
                    BaseAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ExtraSeatAmountSnapshot = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    ExtraSeatCount = table.Column<int>(type: "integer", nullable: false),
                    Subtotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxLabel = table.Column<string>(type: "text", nullable: true),
                    Total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PeriodStart = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PeriodEnd = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IssuedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DueAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PaidAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExternalInvoiceId = table.Column<string>(type: "text", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingInvoices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingInvoices_BillingPlanPrices_BillingPlanPriceId",
                        column: x => x.BillingPlanPriceId,
                        principalTable: "BillingPlanPrices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingInvoices_BillingPlanVersions_BillingPlanVersionId",
                        column: x => x.BillingPlanVersionId,
                        principalTable: "BillingPlanVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingInvoices_TenantSubscriptions_TenantSubscriptionId",
                        column: x => x.TenantSubscriptionId,
                        principalTable: "TenantSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BillingPayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingInvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingGatewayId = table.Column<Guid>(type: "uuid", nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PaidAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FailureReason = table.Column<string>(type: "text", nullable: true),
                    ExternalPaymentId = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingPayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingPayments_BillingGateways_BillingGatewayId",
                        column: x => x.BillingGatewayId,
                        principalTable: "BillingGateways",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingPayments_BillingInvoices_BillingInvoiceId",
                        column: x => x.BillingInvoiceId,
                        principalTable: "BillingInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantFeatureAdjustments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantSubscriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingFeatureId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    UnitPriceSnapshot = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    FullPeriodAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ChargedAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    EffectiveFrom = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EffectiveTo = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PeriodDays = table.Column<int>(type: "integer", nullable: true),
                    RemainingDays = table.Column<int>(type: "integer", nullable: true),
                    ProrationFactor = table.Column<decimal>(type: "numeric", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    BillingInvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    BillingPlanPriceId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CanceledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantFeatureAdjustments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantFeatureAdjustments_BillingFeatures_BillingFeatureId",
                        column: x => x.BillingFeatureId,
                        principalTable: "BillingFeatures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantFeatureAdjustments_BillingInvoices_BillingInvoiceId",
                        column: x => x.BillingInvoiceId,
                        principalTable: "BillingInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantFeatureAdjustments_BillingPlanPrices_BillingPlanPrice~",
                        column: x => x.BillingPlanPriceId,
                        principalTable: "BillingPlanPrices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantFeatureAdjustments_TenantSubscriptions_TenantSubscrip~",
                        column: x => x.TenantSubscriptionId,
                        principalTable: "TenantSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantSubscriptionChanges",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    FromSubscriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ToSubscriptionId = table.Column<Guid>(type: "uuid", nullable: true),
                    TargetPlanVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetPlanPriceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ChangeType = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    PeriodStart = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PeriodEnd = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RemainingDays = table.Column<int>(type: "integer", nullable: false),
                    TotalPeriodDays = table.Column<int>(type: "integer", nullable: false),
                    CurrentPlanPriceSnapshot = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    NewPlanPriceSnapshot = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    UnusedCredit = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    NewPlanProratedAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    AmountPayable = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<int>(type: "integer", nullable: false),
                    BillingInvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantSubscriptionChanges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantSubscriptionChanges_BillingInvoices_BillingInvoiceId",
                        column: x => x.BillingInvoiceId,
                        principalTable: "BillingInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantSubscriptionChanges_BillingPlanPrices_TargetPlanPrice~",
                        column: x => x.TargetPlanPriceId,
                        principalTable: "BillingPlanPrices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantSubscriptionChanges_BillingPlanVersions_TargetPlanVer~",
                        column: x => x.TargetPlanVersionId,
                        principalTable: "BillingPlanVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantSubscriptionChanges_TenantSubscriptions_FromSubscript~",
                        column: x => x.FromSubscriptionId,
                        principalTable: "TenantSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantSubscriptionChanges_TenantSubscriptions_ToSubscriptio~",
                        column: x => x.ToSubscriptionId,
                        principalTable: "TenantSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BillingInvoiceLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingInvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    LineType = table.Column<int>(type: "integer", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: true),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    UnitAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    LineTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TenantFeatureAdjustmentId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingInvoiceLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingInvoiceLines_BillingInvoices_BillingInvoiceId",
                        column: x => x.BillingInvoiceId,
                        principalTable: "BillingInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BillingInvoiceLines_TenantFeatureAdjustments_TenantFeatureA~",
                        column: x => x.TenantFeatureAdjustmentId,
                        principalTable: "TenantFeatureAdjustments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationFeatures_ApplicationId_Code",
                table: "ApplicationFeatures",
                columns: new[] { "ApplicationId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Applications_Code",
                table: "Applications",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingCountries_BillingRegionId",
                table: "BillingCountries",
                column: "BillingRegionId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingCountries_CountryCode",
                table: "BillingCountries",
                column: "CountryCode");

            migrationBuilder.CreateIndex(
                name: "IX_BillingFeatures_Code",
                table: "BillingFeatures",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingGateways_Code",
                table: "BillingGateways",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoiceLines_BillingInvoiceId",
                table: "BillingInvoiceLines",
                column: "BillingInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoiceLines_TenantFeatureAdjustmentId",
                table: "BillingInvoiceLines",
                column: "TenantFeatureAdjustmentId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoices_BillingPlanPriceId",
                table: "BillingInvoices",
                column: "BillingPlanPriceId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoices_BillingPlanVersionId",
                table: "BillingInvoices",
                column: "BillingPlanVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoices_Number",
                table: "BillingInvoices",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoices_TenantSubscriptionId",
                table: "BillingInvoices",
                column: "TenantSubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPayments_BillingGatewayId",
                table: "BillingPayments",
                column: "BillingGatewayId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPayments_BillingInvoiceId",
                table: "BillingPayments",
                column: "BillingInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanFeatures_ApplicationFeatureId",
                table: "BillingPlanFeatures",
                column: "ApplicationFeatureId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanFeatures_BillingPlanVersionId_ApplicationFeature~",
                table: "BillingPlanFeatures",
                columns: new[] { "BillingPlanVersionId", "ApplicationFeatureId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPresentationItems_ApplicationFeatureId",
                table: "BillingPlanPresentationItems",
                column: "ApplicationFeatureId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPresentationItems_ParentItemId",
                table: "BillingPlanPresentationItems",
                column: "ParentItemId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPresentationItems_SectionId",
                table: "BillingPlanPresentationItems",
                column: "SectionId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPresentations_ApplicationId",
                table: "BillingPlanPresentations",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPresentations_BillingPlanVersionId",
                table: "BillingPlanPresentations",
                column: "BillingPlanVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPresentationSections_PresentationId",
                table: "BillingPlanPresentationSections",
                column: "PresentationId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPriceFeatureExtras_BillingFeatureId",
                table: "BillingPlanPriceFeatureExtras",
                column: "BillingFeatureId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPriceFeatureExtras_BillingPlanPriceId_BillingFea~",
                table: "BillingPlanPriceFeatureExtras",
                columns: new[] { "BillingPlanPriceId", "BillingFeatureId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPriceGateways_BillingGatewayId",
                table: "BillingPlanPriceGateways",
                column: "BillingGatewayId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPriceGateways_BillingPlanPriceId_BillingGatewayId",
                table: "BillingPlanPriceGateways",
                columns: new[] { "BillingPlanPriceId", "BillingGatewayId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPrices_BillingPlanVersionId_BillingRegionId_Inte~",
                table: "BillingPlanPrices",
                columns: new[] { "BillingPlanVersionId", "BillingRegionId", "Interval" },
                unique: true,
                filter: "\"IsActive\" = TRUE");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPrices_BillingRegionId",
                table: "BillingPlanPrices",
                column: "BillingRegionId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPrices_ReplacedPriceId",
                table: "BillingPlanPrices",
                column: "ReplacedPriceId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlans_Code",
                table: "BillingPlans",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanVersions_BillingPlanId",
                table: "BillingPlanVersions",
                column: "BillingPlanId",
                unique: true,
                filter: "\"IsCurrent\" = TRUE");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanVersions_BillingPlanId_VersionNumber",
                table: "BillingPlanVersions",
                columns: new[] { "BillingPlanId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanVersions_ReplacedVersionId",
                table: "BillingPlanVersions",
                column: "ReplacedVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingRegionGateways_BillingGatewayId",
                table: "BillingRegionGateways",
                column: "BillingGatewayId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingRegionGateways_BillingRegionId_BillingGatewayId",
                table: "BillingRegionGateways",
                columns: new[] { "BillingRegionId", "BillingGatewayId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingRegions_Code",
                table: "BillingRegions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingWebhookEvents_GatewayCode_ExternalEventId",
                table: "BillingWebhookEvents",
                columns: new[] { "GatewayCode", "ExternalEventId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationDetails_BillingCountryId",
                table: "OrganizationDetails",
                column: "BillingCountryId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationDetails_OwnerUserId",
                table: "OrganizationDetails",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationDetails_TenantId",
                table: "OrganizationDetails",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Organizations_MattermostOrganizationId",
                table: "Organizations",
                column: "MattermostOrganizationId",
                unique: true,
                filter: "\"MattermostOrganizationId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Organizations_Slug",
                table: "Organizations",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Organizations_SuitesOrganizationId",
                table: "Organizations",
                column: "SuitesOrganizationId",
                unique: true,
                filter: "\"SuitesOrganizationId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Organizations_TimeLinksOrganizationId",
                table: "Organizations",
                column: "TimeLinksOrganizationId",
                unique: true,
                filter: "\"TimeLinksOrganizationId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationSettings_TenantId",
                table: "OrganizationSettings",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_ParentPermissionName",
                table: "Permissions",
                column: "ParentPermissionName");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_PermissionName",
                table: "RolePermissions",
                column: "PermissionName");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_RoleId",
                table: "RolePermissions",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureAdjustments_BillingFeatureId",
                table: "TenantFeatureAdjustments",
                column: "BillingFeatureId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureAdjustments_BillingInvoiceId",
                table: "TenantFeatureAdjustments",
                column: "BillingInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureAdjustments_BillingPlanPriceId",
                table: "TenantFeatureAdjustments",
                column: "BillingPlanPriceId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureAdjustments_TenantSubscriptionId_BillingFeatur~",
                table: "TenantFeatureAdjustments",
                columns: new[] { "TenantSubscriptionId", "BillingFeatureId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_BillingFeatureId",
                table: "TenantFeatureOverrides",
                column: "BillingFeatureId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_TenantId_BillingFeatureId",
                table: "TenantFeatureOverrides",
                columns: new[] { "TenantId", "BillingFeatureId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptionChanges_BillingInvoiceId",
                table: "TenantSubscriptionChanges",
                column: "BillingInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptionChanges_FromSubscriptionId",
                table: "TenantSubscriptionChanges",
                column: "FromSubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptionChanges_TargetPlanPriceId",
                table: "TenantSubscriptionChanges",
                column: "TargetPlanPriceId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptionChanges_TargetPlanVersionId",
                table: "TenantSubscriptionChanges",
                column: "TargetPlanVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptionChanges_TenantId_Status",
                table: "TenantSubscriptionChanges",
                columns: new[] { "TenantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptionChanges_ToSubscriptionId",
                table: "TenantSubscriptionChanges",
                column: "ToSubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_BillingCountryId",
                table: "TenantSubscriptions",
                column: "BillingCountryId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_BillingPlanPriceId",
                table: "TenantSubscriptions",
                column: "BillingPlanPriceId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_BillingPlanVersionId",
                table: "TenantSubscriptions",
                column: "BillingPlanVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_ReplacedSubscriptionId",
                table: "TenantSubscriptions",
                column: "ReplacedSubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_TenantId",
                table: "TenantSubscriptions",
                column: "TenantId",
                unique: true,
                filter: "\"IsCurrent\" = TRUE");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_TenantId_StartedAt",
                table: "TenantSubscriptions",
                columns: new[] { "TenantId", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_UsageCounters_TenantId_FeatureCode_PeriodStart",
                table: "UsageCounters",
                columns: new[] { "TenantId", "FeatureCode", "PeriodStart" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserLoginHistories_UserId",
                table: "UserLoginHistories",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserLoginTokens_UserId",
                table: "UserLoginTokens",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_RoleId",
                table: "Users",
                column: "RoleId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BillingInvoiceLines");

            migrationBuilder.DropTable(
                name: "BillingPayments");

            migrationBuilder.DropTable(
                name: "BillingPlanFeatures");

            migrationBuilder.DropTable(
                name: "BillingPlanPresentationItems");

            migrationBuilder.DropTable(
                name: "BillingPlanPriceFeatureExtras");

            migrationBuilder.DropTable(
                name: "BillingPlanPriceGateways");

            migrationBuilder.DropTable(
                name: "BillingRegionGateways");

            migrationBuilder.DropTable(
                name: "BillingWebhookEvents");

            migrationBuilder.DropTable(
                name: "OrganizationDetails");

            migrationBuilder.DropTable(
                name: "OrganizationSettings");

            migrationBuilder.DropTable(
                name: "RolePermissions");

            migrationBuilder.DropTable(
                name: "TenantFeatureOverrides");

            migrationBuilder.DropTable(
                name: "TenantSubscriptionChanges");

            migrationBuilder.DropTable(
                name: "UsageCounters");

            migrationBuilder.DropTable(
                name: "UserLoginHistories");

            migrationBuilder.DropTable(
                name: "UserLoginTokens");

            migrationBuilder.DropTable(
                name: "TenantFeatureAdjustments");

            migrationBuilder.DropTable(
                name: "ApplicationFeatures");

            migrationBuilder.DropTable(
                name: "BillingPlanPresentationSections");

            migrationBuilder.DropTable(
                name: "BillingGateways");

            migrationBuilder.DropTable(
                name: "Organizations");

            migrationBuilder.DropTable(
                name: "Permissions");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "BillingFeatures");

            migrationBuilder.DropTable(
                name: "BillingInvoices");

            migrationBuilder.DropTable(
                name: "BillingPlanPresentations");

            migrationBuilder.DropTable(
                name: "Roles");

            migrationBuilder.DropTable(
                name: "TenantSubscriptions");

            migrationBuilder.DropTable(
                name: "Applications");

            migrationBuilder.DropTable(
                name: "BillingCountries");

            migrationBuilder.DropTable(
                name: "BillingPlanPrices");

            migrationBuilder.DropTable(
                name: "Countries");

            migrationBuilder.DropTable(
                name: "BillingPlanVersions");

            migrationBuilder.DropTable(
                name: "BillingRegions");

            migrationBuilder.DropTable(
                name: "BillingPlans");
        }
    }
}
