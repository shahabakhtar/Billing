using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PlanPublishSchedule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PublishFailedReason",
                table: "BillingPlanVersions",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PublishScheduledAt",
                table: "BillingPlanVersions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PublishScheduledBy",
                table: "BillingPlanVersions",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanVersions_PublishScheduledAt",
                table: "BillingPlanVersions",
                column: "PublishScheduledAt",
                filter: "\"PublishScheduledAt\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BillingPlanVersions_PublishSchedule",
                table: "BillingPlanVersions",
                sql: "(\"PublishScheduledAt\" IS NULL) = (\"PublishScheduledBy\" IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BillingPlanVersions_PublishScheduledAt",
                table: "BillingPlanVersions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BillingPlanVersions_PublishSchedule",
                table: "BillingPlanVersions");

            migrationBuilder.DropColumn(
                name: "PublishFailedReason",
                table: "BillingPlanVersions");

            migrationBuilder.DropColumn(
                name: "PublishScheduledAt",
                table: "BillingPlanVersions");

            migrationBuilder.DropColumn(
                name: "PublishScheduledBy",
                table: "BillingPlanVersions");
        }
    }
}
