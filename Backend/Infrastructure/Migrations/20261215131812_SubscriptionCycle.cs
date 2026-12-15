using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SubscriptionCycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TenantSubscriptions_TenantSubscriptions_ReplacedSubscriptio~",
                table: "TenantSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_TenantSubscriptions_ReplacedSubscriptionId",
                table: "TenantSubscriptions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TenantSubscriptions_CancellationReason",
                table: "TenantSubscriptions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TenantSubscriptions_Current",
                table: "TenantSubscriptions");

            // One-time data conversion (approved 2026-12-15): a renewal no longer creates a subscription, so what the
            // Renewed ones hold moves to the organization's latest subscription and they are deleted, then the statuses
            // are renumbered (Trialing 0, Pending 1, Active 2, Grace 3, Unpaid 4, Cancelled 5).
            migrationBuilder.Sql(@"
                CREATE TABLE ""RenewedMap"" AS
                SELECT r.""Id"" AS ""RenewedId"",
                       (SELECT s.""Id"" FROM ""TenantSubscriptions"" s
                        WHERE s.""TenantId"" = r.""TenantId"" AND s.""Status"" <> 7
                        ORDER BY s.""StartedAt"" DESC LIMIT 1) AS ""TargetId""
                FROM ""TenantSubscriptions"" r WHERE r.""Status"" = 7;
                DELETE FROM ""RenewedMap"" WHERE ""TargetId"" IS NULL;

                UPDATE ""TenantFeatureAdjustments"" a SET ""Status"" = 3
                FROM ""RenewedMap"" m WHERE a.""TenantSubscriptionId"" = m.""RenewedId"" AND a.""Status"" = 1;
                UPDATE ""BillingInvoices"" i SET ""TenantSubscriptionId"" = m.""TargetId""
                FROM ""RenewedMap"" m WHERE i.""TenantSubscriptionId"" = m.""RenewedId"";
                UPDATE ""TenantFeatureAdjustments"" a SET ""TenantSubscriptionId"" = m.""TargetId""
                FROM ""RenewedMap"" m WHERE a.""TenantSubscriptionId"" = m.""RenewedId"";
                UPDATE ""InvoiceDueDateExtensions"" e SET ""TenantSubscriptionId"" = m.""TargetId""
                FROM ""RenewedMap"" m WHERE e.""TenantSubscriptionId"" = m.""RenewedId"";
                UPDATE ""TenantSubscriptionChanges"" c SET ""FromSubscriptionId"" = m.""TargetId""
                FROM ""RenewedMap"" m WHERE c.""FromSubscriptionId"" = m.""RenewedId"";
                UPDATE ""TenantSubscriptionChanges"" c SET ""ToSubscriptionId"" = m.""TargetId""
                FROM ""RenewedMap"" m WHERE c.""ToSubscriptionId"" = m.""RenewedId"";

                DELETE FROM ""SubscriptionPlanPriceFeatureExtras"" x USING ""RenewedMap"" m WHERE x.""TenantSubscriptionId"" = m.""RenewedId"";
                DELETE FROM ""SubscriptionPlanFeatures"" x USING ""RenewedMap"" m WHERE x.""TenantSubscriptionId"" = m.""RenewedId"";
                DELETE FROM ""SubscriptionPlanApplications"" x USING ""RenewedMap"" m WHERE x.""TenantSubscriptionId"" = m.""RenewedId"";
                DELETE FROM ""SubscriptionPlanPrices"" x USING ""RenewedMap"" m WHERE x.""TenantSubscriptionId"" = m.""RenewedId"";
                DELETE FROM ""TenantSubscriptions"" s USING ""RenewedMap"" m WHERE s.""Id"" = m.""RenewedId"";
                DROP TABLE ""RenewedMap"";

                UPDATE ""TenantSubscriptions"" SET ""Status"" = CASE ""Status""
                    WHEN 1 THEN 2 WHEN 3 THEN 5 WHEN 5 THEN 1 WHEN 6 THEN 3 ELSE ""Status"" END;
            ");

            migrationBuilder.DropIndex(
                name: "IX_BillingInvoices_TenantSubscriptionId",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "RenewalStoppedAt",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "RenewalStoppedReason",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "ReplacedSubscriptionId",
                table: "TenantSubscriptions");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantSubscriptions_CancellationReason",
                table: "TenantSubscriptions",
                sql: "(\"Status\" = 5) = (\"CancellationReason\" IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantSubscriptions_Current",
                table: "TenantSubscriptions",
                sql: "NOT \"IsCurrent\" OR \"Status\" <> 5");

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoices_TenantSubscriptionId_PeriodStart",
                table: "BillingInvoices",
                columns: new[] { "TenantSubscriptionId", "PeriodStart" },
                unique: true,
                filter: "\"Kind\" = 1 AND \"Status\" <> 6");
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

            // The Renewed rows deleted by Up cannot be brought back; only the status numbers are restored.
            migrationBuilder.Sql(@"
                UPDATE ""TenantSubscriptions"" SET ""Status"" = CASE ""Status""
                    WHEN 2 THEN 1 WHEN 5 THEN 3 WHEN 1 THEN 5 WHEN 3 THEN 6 ELSE ""Status"" END;
                UPDATE ""TenantFeatureAdjustments"" SET ""Status"" = 1 WHERE ""Status"" = 3;
            ");

            migrationBuilder.DropIndex(
                name: "IX_BillingInvoices_TenantSubscriptionId_PeriodStart",
                table: "BillingInvoices");

            migrationBuilder.AddColumn<DateTime>(
                name: "RenewalStoppedAt",
                table: "TenantSubscriptions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RenewalStoppedReason",
                table: "TenantSubscriptions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReplacedSubscriptionId",
                table: "TenantSubscriptions",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_ReplacedSubscriptionId",
                table: "TenantSubscriptions",
                column: "ReplacedSubscriptionId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantSubscriptions_CancellationReason",
                table: "TenantSubscriptions",
                sql: "(\"Status\" = 3) = (\"CancellationReason\" IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantSubscriptions_Current",
                table: "TenantSubscriptions",
                sql: "NOT \"IsCurrent\" OR \"Status\" NOT IN (3, 7)");

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoices_TenantSubscriptionId",
                table: "BillingInvoices",
                column: "TenantSubscriptionId");

            migrationBuilder.AddForeignKey(
                name: "FK_TenantSubscriptions_TenantSubscriptions_ReplacedSubscriptio~",
                table: "TenantSubscriptions",
                column: "ReplacedSubscriptionId",
                principalTable: "TenantSubscriptions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
