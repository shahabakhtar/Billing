using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RemoveBillingFeature : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BillingPlanPriceFeatureExtras_BillingFeatures_BillingFeatur~",
                table: "BillingPlanPriceFeatureExtras");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantFeatureAdjustments_BillingFeatures_BillingFeatureId",
                table: "TenantFeatureAdjustments");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantFeatureOverrides_BillingFeatures_BillingFeatureId",
                table: "TenantFeatureOverrides");

            migrationBuilder.DropTable(
                name: "BillingFeatures");

            migrationBuilder.RenameColumn(
                name: "BillingFeatureId",
                table: "TenantFeatureOverrides",
                newName: "ApplicationFeatureId");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureOverrides_TenantId_BillingFeatureId",
                table: "TenantFeatureOverrides",
                newName: "IX_TenantFeatureOverrides_TenantId_ApplicationFeatureId");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureOverrides_BillingFeatureId",
                table: "TenantFeatureOverrides",
                newName: "IX_TenantFeatureOverrides_ApplicationFeatureId");

            migrationBuilder.RenameColumn(
                name: "BillingFeatureId",
                table: "TenantFeatureAdjustments",
                newName: "ApplicationFeatureId");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureAdjustments_TenantSubscriptionId_BillingFeatur~",
                table: "TenantFeatureAdjustments",
                newName: "IX_TenantFeatureAdjustments_TenantSubscriptionId_ApplicationFe~");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureAdjustments_BillingFeatureId",
                table: "TenantFeatureAdjustments",
                newName: "IX_TenantFeatureAdjustments_ApplicationFeatureId");

            migrationBuilder.RenameColumn(
                name: "BillingFeatureId",
                table: "BillingPlanPriceFeatureExtras",
                newName: "BillingPlanFeatureId");

            migrationBuilder.RenameIndex(
                name: "IX_BillingPlanPriceFeatureExtras_BillingPlanPriceId_BillingFea~",
                table: "BillingPlanPriceFeatureExtras",
                newName: "IX_BillingPlanPriceFeatureExtras_BillingPlanPriceId_BillingPla~");

            migrationBuilder.RenameIndex(
                name: "IX_BillingPlanPriceFeatureExtras_BillingFeatureId",
                table: "BillingPlanPriceFeatureExtras",
                newName: "IX_BillingPlanPriceFeatureExtras_BillingPlanFeatureId");

            migrationBuilder.AddForeignKey(
                name: "FK_BillingPlanPriceFeatureExtras_BillingPlanFeatures_BillingPl~",
                table: "BillingPlanPriceFeatureExtras",
                column: "BillingPlanFeatureId",
                principalTable: "BillingPlanFeatures",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantFeatureAdjustments_ApplicationFeatures_ApplicationFea~",
                table: "TenantFeatureAdjustments",
                column: "ApplicationFeatureId",
                principalTable: "ApplicationFeatures",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantFeatureOverrides_ApplicationFeatures_ApplicationFeatu~",
                table: "TenantFeatureOverrides",
                column: "ApplicationFeatureId",
                principalTable: "ApplicationFeatures",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BillingPlanPriceFeatureExtras_BillingPlanFeatures_BillingPl~",
                table: "BillingPlanPriceFeatureExtras");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantFeatureAdjustments_ApplicationFeatures_ApplicationFea~",
                table: "TenantFeatureAdjustments");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantFeatureOverrides_ApplicationFeatures_ApplicationFeatu~",
                table: "TenantFeatureOverrides");

            migrationBuilder.RenameColumn(
                name: "ApplicationFeatureId",
                table: "TenantFeatureOverrides",
                newName: "BillingFeatureId");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureOverrides_TenantId_ApplicationFeatureId",
                table: "TenantFeatureOverrides",
                newName: "IX_TenantFeatureOverrides_TenantId_BillingFeatureId");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureOverrides_ApplicationFeatureId",
                table: "TenantFeatureOverrides",
                newName: "IX_TenantFeatureOverrides_BillingFeatureId");

            migrationBuilder.RenameColumn(
                name: "ApplicationFeatureId",
                table: "TenantFeatureAdjustments",
                newName: "BillingFeatureId");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureAdjustments_TenantSubscriptionId_ApplicationFe~",
                table: "TenantFeatureAdjustments",
                newName: "IX_TenantFeatureAdjustments_TenantSubscriptionId_BillingFeatur~");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureAdjustments_ApplicationFeatureId",
                table: "TenantFeatureAdjustments",
                newName: "IX_TenantFeatureAdjustments_BillingFeatureId");

            migrationBuilder.RenameColumn(
                name: "BillingPlanFeatureId",
                table: "BillingPlanPriceFeatureExtras",
                newName: "BillingFeatureId");

            migrationBuilder.RenameIndex(
                name: "IX_BillingPlanPriceFeatureExtras_BillingPlanPriceId_BillingPla~",
                table: "BillingPlanPriceFeatureExtras",
                newName: "IX_BillingPlanPriceFeatureExtras_BillingPlanPriceId_BillingFea~");

            migrationBuilder.RenameIndex(
                name: "IX_BillingPlanPriceFeatureExtras_BillingPlanFeatureId",
                table: "BillingPlanPriceFeatureExtras",
                newName: "IX_BillingPlanPriceFeatureExtras_BillingFeatureId");

            migrationBuilder.CreateTable(
                name: "BillingFeatures",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    UnitLabel = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingFeatures", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BillingFeatures_Code",
                table: "BillingFeatures",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_BillingPlanPriceFeatureExtras_BillingFeatures_BillingFeatur~",
                table: "BillingPlanPriceFeatureExtras",
                column: "BillingFeatureId",
                principalTable: "BillingFeatures",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantFeatureAdjustments_BillingFeatures_BillingFeatureId",
                table: "TenantFeatureAdjustments",
                column: "BillingFeatureId",
                principalTable: "BillingFeatures",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantFeatureOverrides_BillingFeatures_BillingFeatureId",
                table: "TenantFeatureOverrides",
                column: "BillingFeatureId",
                principalTable: "BillingFeatures",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
