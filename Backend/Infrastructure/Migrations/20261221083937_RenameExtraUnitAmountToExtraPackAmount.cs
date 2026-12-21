using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RenameExtraUnitAmountToExtraPackAmount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_SubscriptionPlanPriceFeatureExtras_Amount",
                table: "SubscriptionPlanPriceFeatureExtras");

            migrationBuilder.RenameColumn(
                name: "ExtraUnitAmount",
                table: "SubscriptionPlanPriceFeatureExtras",
                newName: "ExtraPackAmount");

            migrationBuilder.RenameColumn(
                name: "ExtraUnitAmount",
                table: "BillingPlanPriceFeatureExtras",
                newName: "ExtraPackAmount");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SubscriptionPlanPriceFeatureExtras_Amount",
                table: "SubscriptionPlanPriceFeatureExtras",
                sql: "\"ExtraPackAmount\" >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_SubscriptionPlanPriceFeatureExtras_Amount",
                table: "SubscriptionPlanPriceFeatureExtras");

            migrationBuilder.RenameColumn(
                name: "ExtraPackAmount",
                table: "SubscriptionPlanPriceFeatureExtras",
                newName: "ExtraUnitAmount");

            migrationBuilder.RenameColumn(
                name: "ExtraPackAmount",
                table: "BillingPlanPriceFeatureExtras",
                newName: "ExtraUnitAmount");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SubscriptionPlanPriceFeatureExtras_Amount",
                table: "SubscriptionPlanPriceFeatureExtras",
                sql: "\"ExtraUnitAmount\" >= 0");
        }
    }
}
