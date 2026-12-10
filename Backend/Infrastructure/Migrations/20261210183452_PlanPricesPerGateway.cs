using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PlanPricesPerGateway : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BillingPlanPriceGateways");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TenantSubscriptions_Current",
                table: "TenantSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_BillingPlanPrices_BillingPlanVersionId_BillingRegionId",
                table: "BillingPlanPrices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingInvoices_Plan",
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

            migrationBuilder.AddColumn<string>(
                name: "StatusReason",
                table: "TenantSubscriptions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SuspendedAt",
                table: "TenantSubscriptions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BillingGatewayId",
                table: "SubscriptionPlanPrices",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BillingGatewayId",
                table: "BillingPlanPrices",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "BillingGatewayId",
                table: "BillingInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantSubscriptions_Current",
                table: "TenantSubscriptions",
                sql: "NOT \"IsCurrent\" OR \"Status\" NOT IN (3, 4, 7, 8)");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlanPrices_BillingGatewayId",
                table: "SubscriptionPlanPrices",
                column: "BillingGatewayId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPrices_BillingGatewayId",
                table: "BillingPlanPrices",
                column: "BillingGatewayId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPrices_BillingPlanVersionId_BillingRegionId_Bill~",
                table: "BillingPlanPrices",
                columns: new[] { "BillingPlanVersionId", "BillingRegionId", "BillingGatewayId" },
                unique: true,
                filter: "\"IsActive\" = TRUE");

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoices_BillingGatewayId",
                table: "BillingInvoices",
                column: "BillingGatewayId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingInvoices_Plan",
                table: "BillingInvoices",
                sql: "(\"BillingPlanVersionId\" IS NULL) = (\"BillingPlanPriceId\" IS NULL) AND (\"BillingPlanVersionId\" IS NULL) = (\"BillingGatewayId\" IS NULL) AND (\"BillingPlanVersionId\" IS NOT NULL OR \"Kind\" = 4)");

            migrationBuilder.AddForeignKey(
                name: "FK_BillingInvoices_BillingGateways_BillingGatewayId",
                table: "BillingInvoices",
                column: "BillingGatewayId",
                principalTable: "BillingGateways",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BillingPlanPrices_BillingGateways_BillingGatewayId",
                table: "BillingPlanPrices",
                column: "BillingGatewayId",
                principalTable: "BillingGateways",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SubscriptionPlanPrices_BillingGateways_BillingGatewayId",
                table: "SubscriptionPlanPrices",
                column: "BillingGatewayId",
                principalTable: "BillingGateways",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BillingInvoices_BillingGateways_BillingGatewayId",
                table: "BillingInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_BillingPlanPrices_BillingGateways_BillingGatewayId",
                table: "BillingPlanPrices");

            migrationBuilder.DropForeignKey(
                name: "FK_SubscriptionPlanPrices_BillingGateways_BillingGatewayId",
                table: "SubscriptionPlanPrices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TenantSubscriptions_Current",
                table: "TenantSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_SubscriptionPlanPrices_BillingGatewayId",
                table: "SubscriptionPlanPrices");

            migrationBuilder.DropIndex(
                name: "IX_BillingPlanPrices_BillingGatewayId",
                table: "BillingPlanPrices");

            migrationBuilder.DropIndex(
                name: "IX_BillingPlanPrices_BillingPlanVersionId_BillingRegionId_Bill~",
                table: "BillingPlanPrices");

            migrationBuilder.DropIndex(
                name: "IX_BillingInvoices_BillingGatewayId",
                table: "BillingInvoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingInvoices_Plan",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "RenewalStoppedAt",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "RenewalStoppedReason",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "StatusReason",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "SuspendedAt",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "BillingGatewayId",
                table: "SubscriptionPlanPrices");

            migrationBuilder.DropColumn(
                name: "BillingGatewayId",
                table: "BillingPlanPrices");

            migrationBuilder.DropColumn(
                name: "BillingGatewayId",
                table: "BillingInvoices");

            migrationBuilder.CreateTable(
                name: "BillingPlanPriceGateways",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingGatewayId = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingPlanPriceId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingPlanPriceGateways", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingPlanPriceGateways_BillingGateways_BillingGatewayId",
                        column: x => x.BillingGatewayId,
                        principalTable: "BillingGateways",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingPlanPriceGateways_BillingPlanPrices_BillingPlanPrice~",
                        column: x => x.BillingPlanPriceId,
                        principalTable: "BillingPlanPrices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_TenantSubscriptions_Current",
                table: "TenantSubscriptions",
                sql: "NOT \"IsCurrent\" OR \"Status\" NOT IN (3, 4, 7)");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPrices_BillingPlanVersionId_BillingRegionId",
                table: "BillingPlanPrices",
                columns: new[] { "BillingPlanVersionId", "BillingRegionId" },
                unique: true,
                filter: "\"IsActive\" = TRUE");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingInvoices_Plan",
                table: "BillingInvoices",
                sql: "(\"BillingPlanVersionId\" IS NULL) = (\"BillingPlanPriceId\" IS NULL) AND (\"BillingPlanVersionId\" IS NOT NULL OR \"Kind\" = 4)");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPriceGateways_BillingGatewayId",
                table: "BillingPlanPriceGateways",
                column: "BillingGatewayId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPriceGateways_BillingPlanPriceId_BillingGatewayId",
                table: "BillingPlanPriceGateways",
                columns: new[] { "BillingPlanPriceId", "BillingGatewayId" },
                unique: true);
        }
    }
}
