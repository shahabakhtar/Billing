using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InvoiceNumbersExtensionsPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingInvoices_DueOn",
                table: "BillingInvoices");

            migrationBuilder.DropIndex(
                name: "IX_BillingInvoicePayments_BillingGatewayId",
                table: "BillingInvoicePayments");

            migrationBuilder.DropIndex(
                name: "IX_BillingInvoicePayments_BillingInvoiceId",
                table: "BillingInvoicePayments");

            migrationBuilder.AlterColumn<DateOnly>(
                name: "DueOn",
                table: "BillingInvoices",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1),
                oldClrType: typeof(DateOnly),
                oldType: "date",
                oldNullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "OriginalDueOn",
                table: "BillingInvoices",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AlterColumn<string>(
                name: "ExternalPaymentId",
                table: "BillingInvoicePayments",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "BillingGatewayId",
                table: "BillingInvoicePayments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AttachmentPath",
                table: "BillingInvoicePayments",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "BillingInvoicePayments",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RecordedBy",
                table: "BillingInvoicePayments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "InvoiceDueDateExtensions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingInvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantSubscriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    PeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                    OldDueOn = table.Column<DateOnly>(type: "date", nullable: false),
                    NewDueOn = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    ExtendedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    ExtendedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceDueDateExtensions", x => x.Id);
                    table.CheckConstraint("CK_InvoiceDueDateExtensions_Days", "\"NewDueOn\" - \"OldDueOn\" BETWEEN 1 AND 7");
                    table.CheckConstraint("CK_InvoiceDueDateExtensions_Reason", "btrim(\"Reason\") <> ''");
                    table.ForeignKey(
                        name: "FK_InvoiceDueDateExtensions_BillingInvoices_BillingInvoiceId",
                        column: x => x.BillingInvoiceId,
                        principalTable: "BillingInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InvoiceDueDateExtensions_TenantSubscriptions_TenantSubscrip~",
                        column: x => x.TenantSubscriptionId,
                        principalTable: "TenantSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InvoiceNumberCounters",
                columns: table => new
                {
                    Year = table.Column<int>(type: "integer", nullable: false),
                    LastNumber = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceNumberCounters", x => x.Year);
                    table.CheckConstraint("CK_InvoiceNumberCounters_LastNumber", "\"LastNumber\" >= 0");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingInvoices_DueOn",
                table: "BillingInvoices",
                sql: "\"DueOn\" >= \"OriginalDueOn\" AND \"DueOn\" <= \"OriginalDueOn\" + 7");

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoicePayments_BillingGatewayId_ExternalPaymentId",
                table: "BillingInvoicePayments",
                columns: new[] { "BillingGatewayId", "ExternalPaymentId" },
                unique: true,
                filter: "\"ExternalPaymentId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoicePayments_OneSucceeded",
                table: "BillingInvoicePayments",
                column: "BillingInvoiceId",
                unique: true,
                filter: "\"Status\" = 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingInvoicePayments_Amount",
                table: "BillingInvoicePayments",
                sql: "\"Amount\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceDueDateExtensions_BillingInvoiceId",
                table: "InvoiceDueDateExtensions",
                column: "BillingInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceDueDateExtensions_TenantSubscriptionId_PeriodStart",
                table: "InvoiceDueDateExtensions",
                columns: new[] { "TenantSubscriptionId", "PeriodStart" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InvoiceDueDateExtensions");

            migrationBuilder.DropTable(
                name: "InvoiceNumberCounters");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingInvoices_DueOn",
                table: "BillingInvoices");

            migrationBuilder.DropIndex(
                name: "IX_BillingInvoicePayments_BillingGatewayId_ExternalPaymentId",
                table: "BillingInvoicePayments");

            migrationBuilder.DropIndex(
                name: "IX_BillingInvoicePayments_OneSucceeded",
                table: "BillingInvoicePayments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingInvoicePayments_Amount",
                table: "BillingInvoicePayments");

            migrationBuilder.DropColumn(
                name: "OriginalDueOn",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "AttachmentPath",
                table: "BillingInvoicePayments");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "BillingInvoicePayments");

            migrationBuilder.DropColumn(
                name: "RecordedBy",
                table: "BillingInvoicePayments");

            migrationBuilder.AlterColumn<DateOnly>(
                name: "DueOn",
                table: "BillingInvoices",
                type: "date",
                nullable: true,
                oldClrType: typeof(DateOnly),
                oldType: "date");

            migrationBuilder.AlterColumn<string>(
                name: "ExternalPaymentId",
                table: "BillingInvoicePayments",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "BillingGatewayId",
                table: "BillingInvoicePayments",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingInvoices_DueOn",
                table: "BillingInvoices",
                sql: "(\"Kind\" = 1) = (\"DueOn\" IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoicePayments_BillingGatewayId",
                table: "BillingInvoicePayments",
                column: "BillingGatewayId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoicePayments_BillingInvoiceId",
                table: "BillingInvoicePayments",
                column: "BillingInvoiceId");
        }
    }
}
