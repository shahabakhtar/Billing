using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PlanFeatureExtrasDeleteWithFeature : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BillingPlanPriceFeatureExtras_BillingPlanFeatures_BillingPl~",
                table: "BillingPlanPriceFeatureExtras");

            migrationBuilder.AddForeignKey(
                name: "FK_BillingPlanPriceFeatureExtras_BillingPlanFeatures_BillingPl~",
                table: "BillingPlanPriceFeatureExtras",
                column: "BillingPlanFeatureId",
                principalTable: "BillingPlanFeatures",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BillingPlanPriceFeatureExtras_BillingPlanFeatures_BillingPl~",
                table: "BillingPlanPriceFeatureExtras");

            migrationBuilder.AddForeignKey(
                name: "FK_BillingPlanPriceFeatureExtras_BillingPlanFeatures_BillingPl~",
                table: "BillingPlanPriceFeatureExtras",
                column: "BillingPlanFeatureId",
                principalTable: "BillingPlanFeatures",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
