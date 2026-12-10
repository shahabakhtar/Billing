using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class FeatureScheduleAndDeprecatedRule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ApplicationFeatures_Disabled",
                table: "ApplicationFeatures");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ApplicationFeatureHistory_Reason",
                table: "ApplicationFeatureHistory");

            migrationBuilder.AlterColumn<Guid>(
                name: "ChangedBy",
                table: "ApplicationFeatureHistory",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApplicationFeatures_Disabled",
                table: "ApplicationFeatures",
                sql: "(NOT \"IsDisabled\" AND \"DisabledReason\" IS NULL AND \"DisabledMessage\" IS NULL AND \"DisabledUntil\" IS NULL AND \"DisabledAt\" IS NULL AND \"DisabledBy\" IS NULL) OR (\"IsDisabled\" AND \"DisabledReason\" IS NOT NULL AND \"DisabledAt\" IS NOT NULL AND \"DisabledBy\" IS NOT NULL AND (\"DisabledReason\" <> 4 OR btrim(coalesce(\"DisabledMessage\", '')) <> '') AND (\"DisabledReason\" <> 3 OR \"DisabledUntil\" IS NULL))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApplicationFeatureHistory_ChangedBy",
                table: "ApplicationFeatureHistory",
                sql: "(\"Change\" = 2) = (\"ChangedBy\" IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApplicationFeatureHistory_Reason",
                table: "ApplicationFeatureHistory",
                sql: "(\"Change\" = 0 AND \"Reason\" IS NOT NULL AND (\"Reason\" <> 4 OR btrim(coalesce(\"Message\", '')) <> '') AND (\"Reason\" <> 3 OR \"Until\" IS NULL)) OR (\"Change\" <> 0 AND \"Reason\" IS NULL AND \"Message\" IS NULL AND \"Until\" IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ApplicationFeatures_Disabled",
                table: "ApplicationFeatures");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ApplicationFeatureHistory_ChangedBy",
                table: "ApplicationFeatureHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ApplicationFeatureHistory_Reason",
                table: "ApplicationFeatureHistory");

            migrationBuilder.AlterColumn<Guid>(
                name: "ChangedBy",
                table: "ApplicationFeatureHistory",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApplicationFeatures_Disabled",
                table: "ApplicationFeatures",
                sql: "(NOT \"IsDisabled\" AND \"DisabledReason\" IS NULL AND \"DisabledMessage\" IS NULL AND \"DisabledUntil\" IS NULL AND \"DisabledAt\" IS NULL AND \"DisabledBy\" IS NULL) OR (\"IsDisabled\" AND \"DisabledReason\" IS NOT NULL AND \"DisabledAt\" IS NOT NULL AND \"DisabledBy\" IS NOT NULL AND (\"DisabledReason\" <> 4 OR btrim(coalesce(\"DisabledMessage\", '')) <> ''))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApplicationFeatureHistory_Reason",
                table: "ApplicationFeatureHistory",
                sql: "(\"Change\" = 0 AND \"Reason\" IS NOT NULL AND (\"Reason\" <> 4 OR btrim(coalesce(\"Message\", '')) <> '')) OR (\"Change\" <> 0 AND \"Reason\" IS NULL AND \"Message\" IS NULL AND \"Until\" IS NULL)");
        }
    }
}
