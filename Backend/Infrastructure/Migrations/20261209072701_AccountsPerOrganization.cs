using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AccountsPerOrganization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserApplicationAccounts_ApplicationId_ExternalUserId",
                table: "UserApplicationAccounts");

            migrationBuilder.DropIndex(
                name: "IX_UserApplicationAccounts_UserId_ApplicationId",
                table: "UserApplicationAccounts");

            migrationBuilder.AddColumn<Guid>(
                name: "OrganizationId",
                table: "UserApplicationAccounts",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_UserApplicationAccounts_ApplicationId",
                table: "UserApplicationAccounts",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_UserApplicationAccounts_OrganizationId_ApplicationId_Extern~",
                table: "UserApplicationAccounts",
                columns: new[] { "OrganizationId", "ApplicationId", "ExternalUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserApplicationAccounts_UserId_OrganizationId_ApplicationId",
                table: "UserApplicationAccounts",
                columns: new[] { "UserId", "OrganizationId", "ApplicationId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_UserApplicationAccounts_Organizations_OrganizationId",
                table: "UserApplicationAccounts",
                column: "OrganizationId",
                principalTable: "Organizations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_UserApplicationAccounts_Organizations_OrganizationId",
                table: "UserApplicationAccounts");

            migrationBuilder.DropIndex(
                name: "IX_UserApplicationAccounts_ApplicationId",
                table: "UserApplicationAccounts");

            migrationBuilder.DropIndex(
                name: "IX_UserApplicationAccounts_OrganizationId_ApplicationId_Extern~",
                table: "UserApplicationAccounts");

            migrationBuilder.DropIndex(
                name: "IX_UserApplicationAccounts_UserId_OrganizationId_ApplicationId",
                table: "UserApplicationAccounts");

            migrationBuilder.DropColumn(
                name: "OrganizationId",
                table: "UserApplicationAccounts");

            migrationBuilder.CreateIndex(
                name: "IX_UserApplicationAccounts_ApplicationId_ExternalUserId",
                table: "UserApplicationAccounts",
                columns: new[] { "ApplicationId", "ExternalUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserApplicationAccounts_UserId_ApplicationId",
                table: "UserApplicationAccounts",
                columns: new[] { "UserId", "ApplicationId" },
                unique: true);
        }
    }
}
