using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UnrestrictedPlan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsUnrestricted",
                table: "BillingPlans",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlans_IsUnrestricted",
                table: "BillingPlans",
                column: "IsUnrestricted",
                unique: true,
                filter: "\"IsUnrestricted\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BillingPlans_IsUnrestricted",
                table: "BillingPlans");

            migrationBuilder.DropColumn(
                name: "IsUnrestricted",
                table: "BillingPlans");
        }
    }
}
