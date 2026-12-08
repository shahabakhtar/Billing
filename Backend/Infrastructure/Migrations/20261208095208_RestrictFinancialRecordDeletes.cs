using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RestrictFinancialRecordDeletes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BillingInvoiceLines_BillingInvoices_BillingInvoiceId",
                table: "BillingInvoiceLines");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantFeatureAdjustments_TenantSubscriptions_TenantSubscrip~",
                table: "TenantFeatureAdjustments");

            migrationBuilder.DropTable(
                name: "BillingPayments");

            migrationBuilder.CreateTable(
                name: "BillingInvoicePayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingInvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingGatewayId = table.Column<Guid>(type: "uuid", nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PaidAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FailureReason = table.Column<string>(type: "text", nullable: true),
                    ExternalPaymentId = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingInvoicePayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingInvoicePayments_BillingGateways_BillingGatewayId",
                        column: x => x.BillingGatewayId,
                        principalTable: "BillingGateways",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingInvoicePayments_BillingInvoices_BillingInvoiceId",
                        column: x => x.BillingInvoiceId,
                        principalTable: "BillingInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoicePayments_BillingGatewayId",
                table: "BillingInvoicePayments",
                column: "BillingGatewayId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoicePayments_BillingInvoiceId",
                table: "BillingInvoicePayments",
                column: "BillingInvoiceId");

            migrationBuilder.AddForeignKey(
                name: "FK_BillingInvoiceLines_BillingInvoices_BillingInvoiceId",
                table: "BillingInvoiceLines",
                column: "BillingInvoiceId",
                principalTable: "BillingInvoices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantFeatureAdjustments_TenantSubscriptions_TenantSubscrip~",
                table: "TenantFeatureAdjustments",
                column: "TenantSubscriptionId",
                principalTable: "TenantSubscriptions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BillingInvoiceLines_BillingInvoices_BillingInvoiceId",
                table: "BillingInvoiceLines");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantFeatureAdjustments_TenantSubscriptions_TenantSubscrip~",
                table: "TenantFeatureAdjustments");

            migrationBuilder.DropTable(
                name: "BillingInvoicePayments");

            migrationBuilder.CreateTable(
                name: "BillingPayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    BillingGatewayId = table.Column<Guid>(type: "uuid", nullable: true),
                    BillingInvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Currency = table.Column<int>(type: "integer", nullable: false),
                    ExternalPaymentId = table.Column<string>(type: "text", nullable: true),
                    FailureReason = table.Column<string>(type: "text", nullable: true),
                    PaidAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingPayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingPayments_BillingGateways_BillingGatewayId",
                        column: x => x.BillingGatewayId,
                        principalTable: "BillingGateways",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingPayments_BillingInvoices_BillingInvoiceId",
                        column: x => x.BillingInvoiceId,
                        principalTable: "BillingInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BillingPayments_BillingGatewayId",
                table: "BillingPayments",
                column: "BillingGatewayId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPayments_BillingInvoiceId",
                table: "BillingPayments",
                column: "BillingInvoiceId");

            migrationBuilder.AddForeignKey(
                name: "FK_BillingInvoiceLines_BillingInvoices_BillingInvoiceId",
                table: "BillingInvoiceLines",
                column: "BillingInvoiceId",
                principalTable: "BillingInvoices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantFeatureAdjustments_TenantSubscriptions_TenantSubscrip~",
                table: "TenantFeatureAdjustments",
                column: "TenantSubscriptionId",
                principalTable: "TenantSubscriptions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
