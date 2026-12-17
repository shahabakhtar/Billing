using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PolarCustomerIdOnOrganization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrganizationGatewayCustomers");

            migrationBuilder.AddColumn<string>(
                name: "PolarCustomerId",
                table: "Organizations",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StripeCustomerId",
                table: "Organizations",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PolarCustomerId",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "StripeCustomerId",
                table: "Organizations");

            migrationBuilder.CreateTable(
                name: "OrganizationGatewayCustomers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingGatewayId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExternalCustomerId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationGatewayCustomers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrganizationGatewayCustomers_BillingGateways_BillingGateway~",
                        column: x => x.BillingGatewayId,
                        principalTable: "BillingGateways",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrganizationGatewayCustomers_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationGatewayCustomers_BillingGatewayId",
                table: "OrganizationGatewayCustomers",
                column: "BillingGatewayId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationGatewayCustomers_OrgGateway",
                table: "OrganizationGatewayCustomers",
                columns: new[] { "OrganizationId", "BillingGatewayId" },
                unique: true);
        }
    }
}
