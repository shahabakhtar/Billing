using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AppFiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AttachmentPath",
                table: "BillingInvoicePayments");

            migrationBuilder.AddColumn<Guid>(
                name: "AttachmentFileId",
                table: "BillingInvoicePayments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AppFiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Path = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Title = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    StorageType = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppFiles", x => x.Id);
                    table.UniqueConstraint("AK_AppFiles_Id_OrganizationId", x => new { x.Id, x.OrganizationId });
                    table.ForeignKey(
                        name: "FK_AppFiles_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoicePayments_AttachmentFileId_TenantId",
                table: "BillingInvoicePayments",
                columns: new[] { "AttachmentFileId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AppFiles_OrganizationId",
                table: "AppFiles",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_AppFiles_Path",
                table: "AppFiles",
                column: "Path",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_BillingInvoicePayments_AppFiles_AttachmentFileId_TenantId",
                table: "BillingInvoicePayments",
                columns: new[] { "AttachmentFileId", "TenantId" },
                principalTable: "AppFiles",
                principalColumns: new[] { "Id", "OrganizationId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BillingInvoicePayments_AppFiles_AttachmentFileId_TenantId",
                table: "BillingInvoicePayments");

            migrationBuilder.DropTable(
                name: "AppFiles");

            migrationBuilder.DropIndex(
                name: "IX_BillingInvoicePayments_AttachmentFileId_TenantId",
                table: "BillingInvoicePayments");

            migrationBuilder.DropColumn(
                name: "AttachmentFileId",
                table: "BillingInvoicePayments");

            migrationBuilder.AddColumn<string>(
                name: "AttachmentPath",
                table: "BillingInvoicePayments",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }
    }
}
