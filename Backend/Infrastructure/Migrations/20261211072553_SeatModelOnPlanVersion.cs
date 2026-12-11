using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SeatModelOnPlanVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SeatBillingModel",
                table: "BillingPlanFeatures");

            migrationBuilder.AddColumn<int>(
                name: "SeatBillingModel",
                table: "BillingPlanVersions",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SeatBillingModel",
                table: "BillingPlanVersions");

            migrationBuilder.AddColumn<int>(
                name: "SeatBillingModel",
                table: "BillingPlanFeatures",
                type: "integer",
                nullable: true);
        }
    }
}
