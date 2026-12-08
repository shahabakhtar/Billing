using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOrganizationApplications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Organizations_MattermostOrganizationId",
                table: "Organizations");

            migrationBuilder.DropIndex(
                name: "IX_Organizations_SuitesOrganizationId",
                table: "Organizations");

            migrationBuilder.DropIndex(
                name: "IX_Organizations_TimeLinksOrganizationId",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "MattermostOrganizationId",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "SuitesOrganizationId",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "TimeLinksOrganizationId",
                table: "Organizations");

            migrationBuilder.CreateTable(
                name: "OrganizationApplications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExternalOrganizationId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ProvisionedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    DeactivatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeactivatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    DeactivationReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationApplications", x => x.Id);
                    table.CheckConstraint("CK_OrganizationApplications_ExternalOrganizationId", "length(\"ExternalOrganizationId\") > 0");
                    table.ForeignKey(
                        name: "FK_OrganizationApplications_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrganizationApplications_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationApplications_ApplicationId_ExternalOrganization~",
                table: "OrganizationApplications",
                columns: new[] { "ApplicationId", "ExternalOrganizationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationApplications_OrganizationId_ApplicationId",
                table: "OrganizationApplications",
                columns: new[] { "OrganizationId", "ApplicationId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrganizationApplications");

            migrationBuilder.AddColumn<Guid>(
                name: "MattermostOrganizationId",
                table: "Organizations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SuitesOrganizationId",
                table: "Organizations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TimeLinksOrganizationId",
                table: "Organizations",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Organizations_MattermostOrganizationId",
                table: "Organizations",
                column: "MattermostOrganizationId",
                unique: true,
                filter: "\"MattermostOrganizationId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Organizations_SuitesOrganizationId",
                table: "Organizations",
                column: "SuitesOrganizationId",
                unique: true,
                filter: "\"SuitesOrganizationId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Organizations_TimeLinksOrganizationId",
                table: "Organizations",
                column: "TimeLinksOrganizationId",
                unique: true,
                filter: "\"TimeLinksOrganizationId\" IS NOT NULL");
        }
    }
}
