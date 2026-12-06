using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddRoleNameIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NameLower",
                table: "Roles",
                type: "text",
                nullable: true,
                computedColumnSql: "lower(\"Name\")",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "IX_Roles_Portal_Name_Lower",
                table: "Roles",
                columns: new[] { "Portal", "NameLower" },
                unique: true,
                filter: "\"TenantId\" IS NULL AND \"ServiceId\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Roles_Portal_Name_Lower",
                table: "Roles");

            migrationBuilder.DropColumn(
                name: "NameLower",
                table: "Roles");
        }
    }
}
