using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SubscriptionSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TenantSubscriptions_Current",
                table: "TenantSubscriptions");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_TenantSubscriptions_Id_TenantId",
                table: "TenantSubscriptions",
                columns: new[] { "Id", "TenantId" });

            migrationBuilder.CreateTable(
                name: "SubscriptionPlanApplications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantSubscriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionPlanApplications", x => x.Id);
                    table.UniqueConstraint("AK_SubscriptionPlanApplications_Id_TenantSubscriptionId_Tenant~", x => new { x.Id, x.TenantSubscriptionId, x.TenantId, x.ApplicationId });
                    table.ForeignKey(
                        name: "FK_SubscriptionPlanApplications_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubscriptionPlanApplications_TenantSubscriptions_TenantSubs~",
                        columns: x => new { x.TenantSubscriptionId, x.TenantId },
                        principalTable: "TenantSubscriptions",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionPlanPrices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantSubscriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingRegionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Currency = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Interval = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionPlanPrices", x => x.Id);
                    table.UniqueConstraint("AK_SubscriptionPlanPrices_Id_TenantSubscriptionId_TenantId", x => new { x.Id, x.TenantSubscriptionId, x.TenantId });
                    table.CheckConstraint("CK_SubscriptionPlanPrices_Amount", "\"Amount\" >= 0");
                    table.ForeignKey(
                        name: "FK_SubscriptionPlanPrices_BillingRegions_BillingRegionId",
                        column: x => x.BillingRegionId,
                        principalTable: "BillingRegions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubscriptionPlanPrices_TenantSubscriptions_TenantSubscripti~",
                        columns: x => new { x.TenantSubscriptionId, x.TenantId },
                        principalTable: "TenantSubscriptions",
                        principalColumns: new[] { "Id", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionPlanFeatures",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantSubscriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionPlanApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationFeatureId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: true),
                    MaxAdditionalQuantity = table.Column<int>(type: "integer", nullable: false),
                    AdditionalQuantityStep = table.Column<int>(type: "integer", nullable: false),
                    SeatBillingModel = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionPlanFeatures", x => x.Id);
                    table.UniqueConstraint("AK_SubscriptionPlanFeatures_Id_TenantSubscriptionId_TenantId", x => new { x.Id, x.TenantSubscriptionId, x.TenantId });
                    table.CheckConstraint("CK_SubscriptionPlanFeatures_AdditionalQuantityStep", "\"AdditionalQuantityStep\" >= 1");
                    table.CheckConstraint("CK_SubscriptionPlanFeatures_DisabledNoExtras", "\"IsEnabled\" OR \"MaxAdditionalQuantity\" = 0");
                    table.CheckConstraint("CK_SubscriptionPlanFeatures_MaxAdditionalQuantity", "\"MaxAdditionalQuantity\" >= 0 AND \"MaxAdditionalQuantity\" % \"AdditionalQuantityStep\" = 0");
                    table.CheckConstraint("CK_SubscriptionPlanFeatures_Quantity", "\"Quantity\" IS NULL OR \"Quantity\" >= 0");
                    table.ForeignKey(
                        name: "FK_SubscriptionPlanFeatures_ApplicationFeatures_ApplicationFea~",
                        columns: x => new { x.ApplicationFeatureId, x.ApplicationId },
                        principalTable: "ApplicationFeatures",
                        principalColumns: new[] { "Id", "ApplicationId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubscriptionPlanFeatures_SubscriptionPlanApplications_Subsc~",
                        columns: x => new { x.SubscriptionPlanApplicationId, x.TenantSubscriptionId, x.TenantId, x.ApplicationId },
                        principalTable: "SubscriptionPlanApplications",
                        principalColumns: new[] { "Id", "TenantSubscriptionId", "TenantId", "ApplicationId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionPlanPriceFeatureExtras",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantSubscriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionPlanPriceId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionPlanFeatureId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExtraUnitAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionPlanPriceFeatureExtras", x => x.Id);
                    table.CheckConstraint("CK_SubscriptionPlanPriceFeatureExtras_Amount", "\"ExtraUnitAmount\" >= 0");
                    table.ForeignKey(
                        name: "FK_SubscriptionPlanPriceFeatureExtras_SubscriptionPlanFeatures~",
                        columns: x => new { x.SubscriptionPlanFeatureId, x.TenantSubscriptionId, x.TenantId },
                        principalTable: "SubscriptionPlanFeatures",
                        principalColumns: new[] { "Id", "TenantSubscriptionId", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubscriptionPlanPriceFeatureExtras_SubscriptionPlanPrices_S~",
                        columns: x => new { x.SubscriptionPlanPriceId, x.TenantSubscriptionId, x.TenantId },
                        principalTable: "SubscriptionPlanPrices",
                        principalColumns: new[] { "Id", "TenantSubscriptionId", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantSubscriptions_Current",
                table: "TenantSubscriptions",
                sql: "NOT \"IsCurrent\" OR \"Status\" NOT IN (3, 4, 7)");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlanApplications_ApplicationId",
                table: "SubscriptionPlanApplications",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlanApplications_TenantSubscriptionId_Applicati~",
                table: "SubscriptionPlanApplications",
                columns: new[] { "TenantSubscriptionId", "ApplicationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlanApplications_TenantSubscriptionId_TenantId",
                table: "SubscriptionPlanApplications",
                columns: new[] { "TenantSubscriptionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlanFeatures_ApplicationFeatureId_ApplicationId",
                table: "SubscriptionPlanFeatures",
                columns: new[] { "ApplicationFeatureId", "ApplicationId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlanFeatures_SubscriptionPlanApplicationId_Tena~",
                table: "SubscriptionPlanFeatures",
                columns: new[] { "SubscriptionPlanApplicationId", "TenantSubscriptionId", "TenantId", "ApplicationId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlanFeatures_TenantSubscriptionId_ApplicationFe~",
                table: "SubscriptionPlanFeatures",
                columns: new[] { "TenantSubscriptionId", "ApplicationFeatureId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlanPriceFeatureExtras_SubscriptionPlanFeatureI~",
                table: "SubscriptionPlanPriceFeatureExtras",
                columns: new[] { "SubscriptionPlanFeatureId", "TenantSubscriptionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlanPriceFeatureExtras_SubscriptionPlanFeatureId",
                table: "SubscriptionPlanPriceFeatureExtras",
                column: "SubscriptionPlanFeatureId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlanPriceFeatureExtras_SubscriptionPlanPriceId_~",
                table: "SubscriptionPlanPriceFeatureExtras",
                columns: new[] { "SubscriptionPlanPriceId", "TenantSubscriptionId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlanPrices_BillingRegionId",
                table: "SubscriptionPlanPrices",
                column: "BillingRegionId");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlanPrices_TenantSubscriptionId",
                table: "SubscriptionPlanPrices",
                column: "TenantSubscriptionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlanPrices_TenantSubscriptionId_TenantId",
                table: "SubscriptionPlanPrices",
                columns: new[] { "TenantSubscriptionId", "TenantId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SubscriptionPlanPriceFeatureExtras");

            migrationBuilder.DropTable(
                name: "SubscriptionPlanFeatures");

            migrationBuilder.DropTable(
                name: "SubscriptionPlanPrices");

            migrationBuilder.DropTable(
                name: "SubscriptionPlanApplications");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_TenantSubscriptions_Id_TenantId",
                table: "TenantSubscriptions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TenantSubscriptions_Current",
                table: "TenantSubscriptions");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantSubscriptions_Current",
                table: "TenantSubscriptions",
                sql: "NOT \"IsCurrent\" OR \"Status\" NOT IN (3, 4)");
        }
    }
}
