using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InvoiceStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BillingInvoiceLines_BillingInvoiceId",
                table: "BillingInvoiceLines");

            migrationBuilder.DropColumn(
                name: "BaseAmount",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "BilledSeatsSnapshot",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "ExtraSeatAmountSnapshot",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "ExtraSeatCount",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "SeatBillingModelSnapshot",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "Subtotal",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "TaxAmount",
                table: "BillingInvoices");

            migrationBuilder.RenameColumn(
                name: "TaxLabel",
                table: "BillingInvoices",
                newName: "StatusReason");

            migrationBuilder.RenameColumn(
                name: "DueAt",
                table: "BillingInvoices",
                newName: "VoidedAt");

            migrationBuilder.AddColumn<Guid>(
                name: "AddressId",
                table: "OrganizationDetails",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<DateOnly>(
                name: "PeriodStart",
                table: "BillingInvoices",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone");

            migrationBuilder.AlterColumn<DateOnly>(
                name: "PeriodEnd",
                table: "BillingInvoices",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone");

            migrationBuilder.AlterColumn<Guid>(
                name: "BillingPlanVersionId",
                table: "BillingInvoices",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "BillingPlanPriceId",
                table: "BillingInvoices",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAt",
                table: "BillingInvoices",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CancelledBy",
                table: "BillingInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "DueOn",
                table: "BillingInvoices",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PayerAddress",
                table: "BillingInvoices",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PayerEmail",
                table: "BillingInvoices",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PayerName",
                table: "BillingInvoices",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "ReplacesInvoiceId",
                table: "BillingInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SellerAddress",
                table: "BillingInvoices",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SellerEmail",
                table: "BillingInvoices",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SellerName",
                table: "BillingInvoices",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "VoidedBy",
                table: "BillingInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "BillingInvoiceLines",
                type: "text",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApplicationFeatureId",
                table: "BillingInvoiceLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApplicationId",
                table: "BillingInvoiceLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PeriodEnd",
                table: "BillingInvoiceLines",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PeriodStart",
                table: "BillingInvoiceLines",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "BillingInvoiceLines",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "Addresses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Line1 = table.Column<string>(type: "text", nullable: false),
                    Line2 = table.Column<string>(type: "text", nullable: true),
                    City = table.Column<string>(type: "text", nullable: false),
                    State = table.Column<string>(type: "text", nullable: true),
                    PostalCode = table.Column<string>(type: "text", nullable: true),
                    CountryCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Addresses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Addresses_Countries_CountryCode",
                        column: x => x.CountryCode,
                        principalTable: "Countries",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompanyProfiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    LegalName = table.Column<string>(type: "text", nullable: false),
                    RegistrationNumber = table.Column<string>(type: "text", nullable: false),
                    Email = table.Column<string>(type: "text", nullable: false),
                    PhoneNumber = table.Column<string>(type: "text", nullable: false),
                    Website = table.Column<string>(type: "text", nullable: false),
                    AddressId = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyProfiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompanyProfiles_Addresses_AddressId",
                        column: x => x.AddressId,
                        principalTable: "Addresses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationDetails_AddressId",
                table: "OrganizationDetails",
                column: "AddressId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoices_ReplacesInvoiceId",
                table: "BillingInvoices",
                column: "ReplacesInvoiceId",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingInvoices_DueOn",
                table: "BillingInvoices",
                sql: "(\"Kind\" = 1) = (\"DueOn\" IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingInvoices_Period",
                table: "BillingInvoices",
                sql: "\"PeriodEnd\" >= \"PeriodStart\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingInvoices_Plan",
                table: "BillingInvoices",
                sql: "(\"BillingPlanVersionId\" IS NULL) = (\"BillingPlanPriceId\" IS NULL) AND (\"BillingPlanVersionId\" IS NOT NULL OR \"Kind\" = 4)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingInvoices_Total",
                table: "BillingInvoices",
                sql: "\"Total\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoiceLines_ApplicationFeatureId",
                table: "BillingInvoiceLines",
                column: "ApplicationFeatureId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoiceLines_ApplicationId",
                table: "BillingInvoiceLines",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoiceLines_BillingInvoiceId_SortOrder",
                table: "BillingInvoiceLines",
                columns: new[] { "BillingInvoiceId", "SortOrder" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingInvoiceLines_LineTotal",
                table: "BillingInvoiceLines",
                sql: "\"LineTotal\" = \"Quantity\" * \"UnitAmount\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingInvoiceLines_Quantity",
                table: "BillingInvoiceLines",
                sql: "\"Quantity\" > 0");

            migrationBuilder.CreateIndex(
                name: "IX_Addresses_CountryCode",
                table: "Addresses",
                column: "CountryCode");

            migrationBuilder.CreateIndex(
                name: "IX_CompanyProfiles_AddressId",
                table: "CompanyProfiles",
                column: "AddressId");

            migrationBuilder.AddForeignKey(
                name: "FK_BillingInvoiceLines_ApplicationFeatures_ApplicationFeatureId",
                table: "BillingInvoiceLines",
                column: "ApplicationFeatureId",
                principalTable: "ApplicationFeatures",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BillingInvoiceLines_Applications_ApplicationId",
                table: "BillingInvoiceLines",
                column: "ApplicationId",
                principalTable: "Applications",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BillingInvoices_BillingInvoices_ReplacesInvoiceId",
                table: "BillingInvoices",
                column: "ReplacesInvoiceId",
                principalTable: "BillingInvoices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OrganizationDetails_Addresses_AddressId",
                table: "OrganizationDetails",
                column: "AddressId",
                principalTable: "Addresses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BillingInvoiceLines_ApplicationFeatures_ApplicationFeatureId",
                table: "BillingInvoiceLines");

            migrationBuilder.DropForeignKey(
                name: "FK_BillingInvoiceLines_Applications_ApplicationId",
                table: "BillingInvoiceLines");

            migrationBuilder.DropForeignKey(
                name: "FK_BillingInvoices_BillingInvoices_ReplacesInvoiceId",
                table: "BillingInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_OrganizationDetails_Addresses_AddressId",
                table: "OrganizationDetails");

            migrationBuilder.DropTable(
                name: "CompanyProfiles");

            migrationBuilder.DropTable(
                name: "Addresses");

            migrationBuilder.DropIndex(
                name: "IX_OrganizationDetails_AddressId",
                table: "OrganizationDetails");

            migrationBuilder.DropIndex(
                name: "IX_BillingInvoices_ReplacesInvoiceId",
                table: "BillingInvoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingInvoices_DueOn",
                table: "BillingInvoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingInvoices_Period",
                table: "BillingInvoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingInvoices_Plan",
                table: "BillingInvoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingInvoices_Total",
                table: "BillingInvoices");

            migrationBuilder.DropIndex(
                name: "IX_BillingInvoiceLines_ApplicationFeatureId",
                table: "BillingInvoiceLines");

            migrationBuilder.DropIndex(
                name: "IX_BillingInvoiceLines_ApplicationId",
                table: "BillingInvoiceLines");

            migrationBuilder.DropIndex(
                name: "IX_BillingInvoiceLines_BillingInvoiceId_SortOrder",
                table: "BillingInvoiceLines");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingInvoiceLines_LineTotal",
                table: "BillingInvoiceLines");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingInvoiceLines_Quantity",
                table: "BillingInvoiceLines");

            migrationBuilder.DropColumn(
                name: "AddressId",
                table: "OrganizationDetails");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "CancelledBy",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "DueOn",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "PayerAddress",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "PayerEmail",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "PayerName",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "ReplacesInvoiceId",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "SellerAddress",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "SellerEmail",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "SellerName",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "VoidedBy",
                table: "BillingInvoices");

            migrationBuilder.DropColumn(
                name: "ApplicationFeatureId",
                table: "BillingInvoiceLines");

            migrationBuilder.DropColumn(
                name: "ApplicationId",
                table: "BillingInvoiceLines");

            migrationBuilder.DropColumn(
                name: "PeriodEnd",
                table: "BillingInvoiceLines");

            migrationBuilder.DropColumn(
                name: "PeriodStart",
                table: "BillingInvoiceLines");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "BillingInvoiceLines");

            migrationBuilder.RenameColumn(
                name: "VoidedAt",
                table: "BillingInvoices",
                newName: "DueAt");

            migrationBuilder.RenameColumn(
                name: "StatusReason",
                table: "BillingInvoices",
                newName: "TaxLabel");

            migrationBuilder.AlterColumn<DateTime>(
                name: "PeriodStart",
                table: "BillingInvoices",
                type: "timestamp with time zone",
                nullable: false,
                oldClrType: typeof(DateOnly),
                oldType: "date");

            migrationBuilder.AlterColumn<DateTime>(
                name: "PeriodEnd",
                table: "BillingInvoices",
                type: "timestamp with time zone",
                nullable: false,
                oldClrType: typeof(DateOnly),
                oldType: "date");

            migrationBuilder.AlterColumn<Guid>(
                name: "BillingPlanVersionId",
                table: "BillingInvoices",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "BillingPlanPriceId",
                table: "BillingInvoices",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmount",
                table: "BillingInvoices",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "BilledSeatsSnapshot",
                table: "BillingInvoices",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "ExtraSeatAmountSnapshot",
                table: "BillingInvoices",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ExtraSeatCount",
                table: "BillingInvoices",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SeatBillingModelSnapshot",
                table: "BillingInvoices",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "Subtotal",
                table: "BillingInvoices",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxAmount",
                table: "BillingInvoices",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "BillingInvoiceLines",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.CreateIndex(
                name: "IX_BillingInvoiceLines_BillingInvoiceId",
                table: "BillingInvoiceLines",
                column: "BillingInvoiceId");
        }
    }
}
