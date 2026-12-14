using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StatusCleanup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TenantSubscriptions_Current",
                table: "TenantSubscriptions");

            migrationBuilder.RenameColumn(
                name: "CanceledAt",
                table: "TenantSubscriptions",
                newName: "CancelledAt");

            migrationBuilder.RenameColumn(
                name: "CanceledAt",
                table: "TenantFeatureAdjustments",
                newName: "CancelledAt");

            migrationBuilder.AddColumn<int>(
                name: "CancellationReason",
                table: "TenantSubscriptions",
                type: "integer",
                nullable: true);

            // One-time conversion of rows saved with the removed statuses (approved exception to "no raw SQL").
            // Past due (2) becomes Pending (5). Superseded (4), Suspended (8) and Canceled (3) become Cancelled (3).
            // Until now only switching a plan off cancelled a subscription, hence "stopped by admin" (2) for 3 and 8.
            migrationBuilder.Sql("""
                UPDATE "TenantSubscriptions" SET "Status" = 5 WHERE "Status" = 2;
                UPDATE "TenantSubscriptions"
                SET "CancellationReason" = CASE "Status" WHEN 4 THEN 1 ELSE 2 END,
                    "CancelledAt" = COALESCE("CancelledAt", "SuspendedAt", "EndedAt"),
                    "Status" = 3
                WHERE "Status" IN (3, 4, 8);
                UPDATE "BillingInvoices"
                SET "Status" = 6, "CancelledAt" = "VoidedAt", "CancelledBy" = "VoidedBy"
                WHERE "Status" = 5;
                """);

            migrationBuilder.DropColumn(
                name: "SuspendedAt",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "VoidedAt",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "VoidedBy",
                table: "BillingInvoices");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantSubscriptions_CancellationReason",
                table: "TenantSubscriptions",
                sql: "(\"Status\" = 3) = (\"CancellationReason\" IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantSubscriptions_Current",
                table: "TenantSubscriptions",
                sql: "NOT \"IsCurrent\" OR \"Status\" NOT IN (3, 7)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TenantSubscriptions_CancellationReason",
                table: "TenantSubscriptions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TenantSubscriptions_Current",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "CancellationReason",
                table: "TenantSubscriptions");

            migrationBuilder.RenameColumn(
                name: "CancelledAt",
                table: "TenantSubscriptions",
                newName: "SuspendedAt");

            migrationBuilder.RenameColumn(
                name: "CancelledAt",
                table: "TenantFeatureAdjustments",
                newName: "CanceledAt");

            migrationBuilder.AddColumn<DateTime>(
                name: "CanceledAt",
                table: "TenantSubscriptions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VoidedAt",
                table: "BillingInvoices",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "VoidedBy",
                table: "BillingInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantSubscriptions_Current",
                table: "TenantSubscriptions",
                sql: "NOT \"IsCurrent\" OR \"Status\" NOT IN (3, 4, 7, 8)");
        }
    }
}
