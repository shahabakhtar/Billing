using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RegionNamesAndCreatedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "BillingRegions");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "BillingRegions",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "NameLower",
                table: "BillingRegions",
                type: "text",
                nullable: true,
                computedColumnSql: "lower(\"Name\")",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingRegions_Name_Lower",
                table: "BillingRegions",
                column: "NameLower",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BillingRegions_Name_Lower",
                table: "BillingRegions");

            migrationBuilder.DropColumn(
                name: "NameLower",
                table: "BillingRegions");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "BillingRegions");

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "BillingRegions",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }
    }
}
