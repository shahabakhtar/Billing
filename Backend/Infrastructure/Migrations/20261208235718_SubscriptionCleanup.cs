using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SubscriptionCleanup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TenantSubscriptionChanges_TenantId_Status",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropColumn(
                name: "BilledSeats",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "CancelAtPeriodEnd",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "AmountPayable",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropColumn(
                name: "ChangeType",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropColumn(
                name: "CompletedAt",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropColumn(
                name: "CurrentPlanPriceSnapshot",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropColumn(
                name: "NewPlanPriceSnapshot",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropColumn(
                name: "NewPlanProratedAmount",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropColumn(
                name: "PeriodEnd",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropColumn(
                name: "PeriodStart",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropColumn(
                name: "RemainingDays",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropColumn(
                name: "TotalPeriodDays",
                table: "TenantSubscriptionChanges");

            migrationBuilder.RenameColumn(
                name: "UnusedCredit",
                table: "TenantSubscriptionChanges",
                newName: "CreditAmount");

            migrationBuilder.AlterColumn<DateOnly>(
                name: "CurrentPeriodStart",
                table: "TenantSubscriptions",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone");

            migrationBuilder.AlterColumn<DateOnly>(
                name: "CurrentPeriodEnd",
                table: "TenantSubscriptions",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone");

            migrationBuilder.AlterColumn<Guid>(
                name: "ToSubscriptionId",
                table: "TenantSubscriptionChanges",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ChangedBy",
                table: "TenantSubscriptionChanges",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ChangedByAdmin",
                table: "TenantSubscriptionChanges",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Reason",
                table: "TenantSubscriptionChanges",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TrialUsedAt",
                table: "Organizations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CustomerBalanceEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<int>(type: "integer", nullable: false),
                    BillingInvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    TenantSubscriptionChangeId = table.Column<Guid>(type: "uuid", nullable: true),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerBalanceEntries", x => x.Id);
                    table.CheckConstraint("CK_CustomerBalanceEntries_Amount", "\"Amount\" <> 0");
                    table.CheckConstraint("CK_CustomerBalanceEntries_Description", "btrim(\"Description\") <> ''");
                    table.ForeignKey(
                        name: "FK_CustomerBalanceEntries_BillingInvoices_BillingInvoiceId",
                        column: x => x.BillingInvoiceId,
                        principalTable: "BillingInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerBalanceEntries_TenantSubscriptionChanges_TenantSubs~",
                        column: x => x.TenantSubscriptionChangeId,
                        principalTable: "TenantSubscriptionChanges",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantSubscriptions_Current",
                table: "TenantSubscriptions",
                sql: "NOT \"IsCurrent\" OR \"Status\" NOT IN (3, 4)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantSubscriptions_Period",
                table: "TenantSubscriptions",
                sql: "\"CurrentPeriodEnd\" > \"CurrentPeriodStart\"");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptionChanges_TenantId_CreatedAt",
                table: "TenantSubscriptionChanges",
                columns: new[] { "TenantId", "CreatedAt" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantSubscriptionChanges_Admin",
                table: "TenantSubscriptionChanges",
                sql: "NOT \"ChangedByAdmin\" OR (\"ChangedBy\" IS NOT NULL AND btrim(coalesce(\"Reason\", '')) <> '')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantSubscriptionChanges_Credit",
                table: "TenantSubscriptionChanges",
                sql: "\"CreditAmount\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingPlanVersions_TrialDays",
                table: "BillingPlanVersions",
                sql: "\"TrialDays\" BETWEEN 0 AND 365");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingInvoiceLines_Credit",
                table: "BillingInvoiceLines",
                sql: "(\"LineType\" = 3) = (\"UnitAmount\" < 0)");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerBalanceEntries_BillingInvoiceId",
                table: "CustomerBalanceEntries",
                column: "BillingInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerBalanceEntries_TenantId_CreatedAt",
                table: "CustomerBalanceEntries",
                columns: new[] { "TenantId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerBalanceEntries_TenantSubscriptionChangeId",
                table: "CustomerBalanceEntries",
                column: "TenantSubscriptionChangeId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomerBalanceEntries");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TenantSubscriptions_Current",
                table: "TenantSubscriptions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TenantSubscriptions_Period",
                table: "TenantSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_TenantSubscriptionChanges_TenantId_CreatedAt",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TenantSubscriptionChanges_Admin",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TenantSubscriptionChanges_Credit",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingPlanVersions_TrialDays",
                table: "BillingPlanVersions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingInvoiceLines_Credit",
                table: "BillingInvoiceLines");

            migrationBuilder.DropColumn(
                name: "ChangedBy",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropColumn(
                name: "ChangedByAdmin",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropColumn(
                name: "Reason",
                table: "TenantSubscriptionChanges");

            migrationBuilder.DropColumn(
                name: "TrialUsedAt",
                table: "Organizations");

            migrationBuilder.RenameColumn(
                name: "CreditAmount",
                table: "TenantSubscriptionChanges",
                newName: "UnusedCredit");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CurrentPeriodStart",
                table: "TenantSubscriptions",
                type: "timestamp with time zone",
                nullable: false,
                oldClrType: typeof(DateOnly),
                oldType: "date");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CurrentPeriodEnd",
                table: "TenantSubscriptions",
                type: "timestamp with time zone",
                nullable: false,
                oldClrType: typeof(DateOnly),
                oldType: "date");

            migrationBuilder.AddColumn<int>(
                name: "BilledSeats",
                table: "TenantSubscriptions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "CancelAtPeriodEnd",
                table: "TenantSubscriptions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<Guid>(
                name: "ToSubscriptionId",
                table: "TenantSubscriptionChanges",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<decimal>(
                name: "AmountPayable",
                table: "TenantSubscriptionChanges",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "ChangeType",
                table: "TenantSubscriptionChanges",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAt",
                table: "TenantSubscriptionChanges",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CurrentPlanPriceSnapshot",
                table: "TenantSubscriptionChanges",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "NewPlanPriceSnapshot",
                table: "TenantSubscriptionChanges",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "NewPlanProratedAmount",
                table: "TenantSubscriptionChanges",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "PeriodEnd",
                table: "TenantSubscriptionChanges",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "PeriodStart",
                table: "TenantSubscriptionChanges",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<int>(
                name: "RemainingDays",
                table: "TenantSubscriptionChanges",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "TenantSubscriptionChanges",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TotalPeriodDays",
                table: "TenantSubscriptionChanges",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptionChanges_TenantId_Status",
                table: "TenantSubscriptionChanges",
                columns: new[] { "TenantId", "Status" });
        }
    }
}
