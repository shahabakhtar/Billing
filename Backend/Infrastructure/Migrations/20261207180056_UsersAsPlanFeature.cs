using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UsersAsPlanFeature : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AdditionalSeats",
                table: "BillingPlanVersions");

            migrationBuilder.DropColumn(
                name: "IncludedSeats",
                table: "BillingPlanVersions");

            migrationBuilder.DropColumn(
                name: "MinimumSeats",
                table: "BillingPlanVersions");

            migrationBuilder.DropColumn(
                name: "SeatBillingModel",
                table: "BillingPlanVersions");

            migrationBuilder.DropColumn(
                name: "ExtraSeatAmount",
                table: "BillingPlanPrices");

            migrationBuilder.DropColumn(
                name: "IsAdjustable",
                table: "BillingPlanFeatures");

            migrationBuilder.AddColumn<int>(
                name: "AdditionalQuantityStep",
                table: "BillingPlanFeatures",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "MaxAdditionalQuantity",
                table: "BillingPlanFeatures",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SeatBillingModel",
                table: "BillingPlanFeatures",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsMandatory",
                table: "ApplicationFeatures",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingPlanFeatures_AdditionalQuantityStep",
                table: "BillingPlanFeatures",
                sql: "\"AdditionalQuantityStep\" >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingPlanFeatures_MaxAdditionalQuantity",
                table: "BillingPlanFeatures",
                sql: "\"MaxAdditionalQuantity\" >= 0 AND \"MaxAdditionalQuantity\" % \"AdditionalQuantityStep\" = 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingPlanFeatures_Quantity",
                table: "BillingPlanFeatures",
                sql: "\"Quantity\" IS NULL OR \"Quantity\" >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingPlanFeatures_AdditionalQuantityStep",
                table: "BillingPlanFeatures");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingPlanFeatures_MaxAdditionalQuantity",
                table: "BillingPlanFeatures");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingPlanFeatures_Quantity",
                table: "BillingPlanFeatures");

            migrationBuilder.DropColumn(
                name: "AdditionalQuantityStep",
                table: "BillingPlanFeatures");

            migrationBuilder.DropColumn(
                name: "MaxAdditionalQuantity",
                table: "BillingPlanFeatures");

            migrationBuilder.DropColumn(
                name: "SeatBillingModel",
                table: "BillingPlanFeatures");

            migrationBuilder.DropColumn(
                name: "IsMandatory",
                table: "ApplicationFeatures");

            migrationBuilder.AddColumn<int>(
                name: "AdditionalSeats",
                table: "BillingPlanVersions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IncludedSeats",
                table: "BillingPlanVersions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MinimumSeats",
                table: "BillingPlanVersions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SeatBillingModel",
                table: "BillingPlanVersions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "ExtraSeatAmount",
                table: "BillingPlanPrices",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsAdjustable",
                table: "BillingPlanFeatures",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }
    }
}
