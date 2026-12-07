using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MovePlanIntervalToPlan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BillingPlanPrices_BillingPlanVersionId_BillingRegionId_Inte~",
                table: "BillingPlanPrices");

            migrationBuilder.DropColumn(
                name: "Interval",
                table: "BillingPlanPrices");

            migrationBuilder.AddColumn<int>(
                name: "Interval",
                table: "BillingPlans",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPrices_BillingPlanVersionId_BillingRegionId",
                table: "BillingPlanPrices",
                columns: new[] { "BillingPlanVersionId", "BillingRegionId" },
                unique: true,
                filter: "\"IsActive\" = TRUE");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BillingPlanPrices_BillingPlanVersionId_BillingRegionId",
                table: "BillingPlanPrices");

            migrationBuilder.DropColumn(
                name: "Interval",
                table: "BillingPlans");

            migrationBuilder.AddColumn<int>(
                name: "Interval",
                table: "BillingPlanPrices",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPrices_BillingPlanVersionId_BillingRegionId_Inte~",
                table: "BillingPlanPrices",
                columns: new[] { "BillingPlanVersionId", "BillingRegionId", "Interval" },
                unique: true,
                filter: "\"IsActive\" = TRUE");
        }
    }
}
