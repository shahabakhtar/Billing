using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ApplicationFeatureStateAndHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DisabledAt",
                table: "ApplicationFeatures",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DisabledBy",
                table: "ApplicationFeatures",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DisabledMessage",
                table: "ApplicationFeatures",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DisabledReason",
                table: "ApplicationFeatures",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DisabledUntil",
                table: "ApplicationFeatures",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDisabled",
                table: "ApplicationFeatures",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ApplicationFeatureHistory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationFeatureId = table.Column<Guid>(type: "uuid", nullable: false),
                    Change = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<int>(type: "integer", nullable: true),
                    Message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Until = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ChangedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationFeatureHistory", x => x.Id);
                    table.CheckConstraint("CK_ApplicationFeatureHistory_Reason", "(\"Change\" = 0 AND \"Reason\" IS NOT NULL AND (\"Reason\" <> 4 OR btrim(coalesce(\"Message\", '')) <> '')) OR (\"Change\" <> 0 AND \"Reason\" IS NULL AND \"Message\" IS NULL AND \"Until\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_ApplicationFeatureHistory_ApplicationFeatures_ApplicationFe~",
                        column: x => x.ApplicationFeatureId,
                        principalTable: "ApplicationFeatures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApplicationFeatures_Disabled",
                table: "ApplicationFeatures",
                sql: "(NOT \"IsDisabled\" AND \"DisabledReason\" IS NULL AND \"DisabledMessage\" IS NULL AND \"DisabledUntil\" IS NULL AND \"DisabledAt\" IS NULL AND \"DisabledBy\" IS NULL) OR (\"IsDisabled\" AND \"DisabledReason\" IS NOT NULL AND \"DisabledAt\" IS NOT NULL AND \"DisabledBy\" IS NOT NULL AND (\"DisabledReason\" <> 4 OR btrim(coalesce(\"DisabledMessage\", '')) <> ''))");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationFeatureHistory_ApplicationFeatureId_ChangedAt",
                table: "ApplicationFeatureHistory",
                columns: new[] { "ApplicationFeatureId", "ChangedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApplicationFeatureHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ApplicationFeatures_Disabled",
                table: "ApplicationFeatures");

            migrationBuilder.DropColumn(
                name: "DisabledAt",
                table: "ApplicationFeatures");

            migrationBuilder.DropColumn(
                name: "DisabledBy",
                table: "ApplicationFeatures");

            migrationBuilder.DropColumn(
                name: "DisabledMessage",
                table: "ApplicationFeatures");

            migrationBuilder.DropColumn(
                name: "DisabledReason",
                table: "ApplicationFeatures");

            migrationBuilder.DropColumn(
                name: "DisabledUntil",
                table: "ApplicationFeatures");

            migrationBuilder.DropColumn(
                name: "IsDisabled",
                table: "ApplicationFeatures");
        }
    }
}
