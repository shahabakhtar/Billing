using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UseXminConcurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "TenantFeatureAdjustments");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "BillingPlanVersions");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "BillingPlanPresentations");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "BillingInvoices");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "TenantSubscriptions",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "TenantSubscriptionChanges",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "TenantFeatureAdjustments",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "BillingPlanVersions",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "BillingPlanPresentations",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "BillingInvoices",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0]);
        }
    }
}
