using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RegionsAndCountries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BillingCountries_Countries_CountryCode",
                table: "BillingCountries");

            migrationBuilder.DropForeignKey(
                name: "FK_OrganizationDetails_BillingCountries_BillingCountryId",
                table: "OrganizationDetails");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantSubscriptions_BillingCountries_BillingCountryId",
                table: "TenantSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_TenantSubscriptions_BillingCountryId",
                table: "TenantSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_OrganizationDetails_BillingCountryId",
                table: "OrganizationDetails");

            migrationBuilder.DropIndex(
                name: "IX_BillingCountries_CountryCode",
                table: "BillingCountries");

            migrationBuilder.DropColumn(
                name: "BillingCountryId",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "BillingCountryId",
                table: "OrganizationDetails");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "BillingCountries");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "BillingCountries");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "BillingCountries");

            migrationBuilder.AddColumn<string>(
                name: "CountryCode",
                table: "TenantSubscriptions",
                type: "character varying(2)",
                maxLength: 2,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "CountryCode",
                table: "OrganizationDetails",
                type: "character varying(2)",
                maxLength: 2,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "BillingRegions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "Code",
                table: "BillingRegions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "CountryCode",
                table: "BillingCountries",
                type: "character varying(2)",
                maxLength: 2,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(2)",
                oldMaxLength: 2,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_CountryCode",
                table: "TenantSubscriptions",
                column: "CountryCode");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationDetails_CountryCode",
                table: "OrganizationDetails",
                column: "CountryCode");

            migrationBuilder.CreateIndex(
                name: "IX_BillingRegions_OneDefault",
                table: "BillingRegions",
                column: "IsDefault",
                unique: true,
                filter: "\"IsDefault\" = TRUE");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingRegions_DefaultIsActive",
                table: "BillingRegions",
                sql: "NOT \"IsDefault\" OR \"IsActive\"");

            migrationBuilder.CreateIndex(
                name: "IX_BillingCountries_CountryCode",
                table: "BillingCountries",
                column: "CountryCode",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_BillingCountries_Countries_CountryCode",
                table: "BillingCountries",
                column: "CountryCode",
                principalTable: "Countries",
                principalColumn: "Code",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OrganizationDetails_Countries_CountryCode",
                table: "OrganizationDetails",
                column: "CountryCode",
                principalTable: "Countries",
                principalColumn: "Code",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantSubscriptions_Countries_CountryCode",
                table: "TenantSubscriptions",
                column: "CountryCode",
                principalTable: "Countries",
                principalColumn: "Code",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BillingCountries_Countries_CountryCode",
                table: "BillingCountries");

            migrationBuilder.DropForeignKey(
                name: "FK_OrganizationDetails_Countries_CountryCode",
                table: "OrganizationDetails");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantSubscriptions_Countries_CountryCode",
                table: "TenantSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_TenantSubscriptions_CountryCode",
                table: "TenantSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_OrganizationDetails_CountryCode",
                table: "OrganizationDetails");

            migrationBuilder.DropIndex(
                name: "IX_BillingRegions_OneDefault",
                table: "BillingRegions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingRegions_DefaultIsActive",
                table: "BillingRegions");

            migrationBuilder.DropIndex(
                name: "IX_BillingCountries_CountryCode",
                table: "BillingCountries");

            migrationBuilder.DropColumn(
                name: "CountryCode",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "CountryCode",
                table: "OrganizationDetails");

            migrationBuilder.AddColumn<Guid>(
                name: "BillingCountryId",
                table: "TenantSubscriptions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BillingCountryId",
                table: "OrganizationDetails",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "BillingRegions",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "Code",
                table: "BillingRegions",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);

            migrationBuilder.AlterColumn<string>(
                name: "CountryCode",
                table: "BillingCountries",
                type: "character varying(2)",
                maxLength: 2,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(2)",
                oldMaxLength: 2);

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "BillingCountries",
                type: "character varying(2)",
                maxLength: 2,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "BillingCountries",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "BillingCountries",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_BillingCountryId",
                table: "TenantSubscriptions",
                column: "BillingCountryId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationDetails_BillingCountryId",
                table: "OrganizationDetails",
                column: "BillingCountryId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingCountries_CountryCode",
                table: "BillingCountries",
                column: "CountryCode");

            migrationBuilder.AddForeignKey(
                name: "FK_BillingCountries_Countries_CountryCode",
                table: "BillingCountries",
                column: "CountryCode",
                principalTable: "Countries",
                principalColumn: "Code");

            migrationBuilder.AddForeignKey(
                name: "FK_OrganizationDetails_BillingCountries_BillingCountryId",
                table: "OrganizationDetails",
                column: "BillingCountryId",
                principalTable: "BillingCountries",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantSubscriptions_BillingCountries_BillingCountryId",
                table: "TenantSubscriptions",
                column: "BillingCountryId",
                principalTable: "BillingCountries",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
