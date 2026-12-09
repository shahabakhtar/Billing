using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UnlimitedFeatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsUnlimited",
                table: "SubscriptionPlanFeatures",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsUnlimited",
                table: "BillingPlanFeatures",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddCheckConstraint(
                name: "CK_SubscriptionPlanFeatures_Unlimited",
                table: "SubscriptionPlanFeatures",
                sql: "NOT \"IsUnlimited\" OR (\"Quantity\" IS NULL AND \"MaxAdditionalQuantity\" = 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingPlanFeatures_Unlimited",
                table: "BillingPlanFeatures",
                sql: "NOT \"IsUnlimited\" OR (\"Quantity\" IS NULL AND \"MaxAdditionalQuantity\" = 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_SubscriptionPlanFeatures_Unlimited",
                table: "SubscriptionPlanFeatures");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingPlanFeatures_Unlimited",
                table: "BillingPlanFeatures");

            migrationBuilder.DropColumn(
                name: "IsUnlimited",
                table: "SubscriptionPlanFeatures");

            migrationBuilder.DropColumn(
                name: "IsUnlimited",
                table: "BillingPlanFeatures");
        }
    }
}
