using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class OrganizationCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CompanySize",
                table: "OrganizationDetails",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Industry",
                table: "OrganizationDetails",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReferralSource",
                table: "OrganizationDetails",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AttachedInvoiceId",
                table: "EmailOutbox",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmailOutbox_AttachedInvoiceId",
                table: "EmailOutbox",
                column: "AttachedInvoiceId");

            migrationBuilder.AddForeignKey(
                name: "FK_EmailOutbox_BillingInvoices_AttachedInvoiceId",
                table: "EmailOutbox",
                column: "AttachedInvoiceId",
                principalTable: "BillingInvoices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EmailOutbox_BillingInvoices_AttachedInvoiceId",
                table: "EmailOutbox");

            migrationBuilder.DropIndex(
                name: "IX_EmailOutbox_AttachedInvoiceId",
                table: "EmailOutbox");

            migrationBuilder.DropColumn(
                name: "CompanySize",
                table: "OrganizationDetails");

            migrationBuilder.DropColumn(
                name: "Industry",
                table: "OrganizationDetails");

            migrationBuilder.DropColumn(
                name: "ReferralSource",
                table: "OrganizationDetails");

            migrationBuilder.DropColumn(
                name: "AttachedInvoiceId",
                table: "EmailOutbox");
        }
    }
}
