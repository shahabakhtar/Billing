using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class FeatureParents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ParentFeatureId",
                table: "ApplicationFeatures",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationFeatures_ParentFeatureId",
                table: "ApplicationFeatures",
                column: "ParentFeatureId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApplicationFeatures_Parent",
                table: "ApplicationFeatures",
                sql: "\"ParentFeatureId\" <> \"Id\"");

            migrationBuilder.AddForeignKey(
                name: "FK_ApplicationFeatures_ApplicationFeatures_ParentFeatureId",
                table: "ApplicationFeatures",
                column: "ParentFeatureId",
                principalTable: "ApplicationFeatures",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ApplicationFeatures_ApplicationFeatures_ParentFeatureId",
                table: "ApplicationFeatures");

            migrationBuilder.DropIndex(
                name: "IX_ApplicationFeatures_ParentFeatureId",
                table: "ApplicationFeatures");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ApplicationFeatures_Parent",
                table: "ApplicationFeatures");

            migrationBuilder.DropColumn(
                name: "ParentFeatureId",
                table: "ApplicationFeatures");
        }
    }
}
