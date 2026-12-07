using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPlanApplications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BillingPlanFeatures_ApplicationFeatures_ApplicationFeatureId",
                table: "BillingPlanFeatures");

            migrationBuilder.DropForeignKey(
                name: "FK_BillingPlanFeatures_BillingPlanVersions_BillingPlanVersionId",
                table: "BillingPlanFeatures");

            migrationBuilder.DropForeignKey(
                name: "FK_BillingPlanPresentations_Applications_ApplicationId",
                table: "BillingPlanPresentations");

            migrationBuilder.DropForeignKey(
                name: "FK_BillingPlanPresentations_BillingPlanVersions_BillingPlanVer~",
                table: "BillingPlanPresentations");

            migrationBuilder.DropIndex(
                name: "IX_BillingPlanPresentations_ApplicationId",
                table: "BillingPlanPresentations");

            migrationBuilder.DropIndex(
                name: "IX_BillingPlanFeatures_ApplicationFeatureId",
                table: "BillingPlanFeatures");

            migrationBuilder.DropColumn(
                name: "ApplicationId",
                table: "BillingPlanPresentations");

            migrationBuilder.DropColumn(
                name: "ExtraUnitAmount",
                table: "BillingPlanFeatures");

            migrationBuilder.RenameColumn(
                name: "BillingPlanVersionId",
                table: "BillingPlanPresentations",
                newName: "BillingPlanApplicationId");

            migrationBuilder.RenameIndex(
                name: "IX_BillingPlanPresentations_BillingPlanVersionId",
                table: "BillingPlanPresentations",
                newName: "IX_BillingPlanPresentations_BillingPlanApplicationId");

            migrationBuilder.RenameColumn(
                name: "BillingPlanVersionId",
                table: "BillingPlanFeatures",
                newName: "BillingPlanApplicationId");

            migrationBuilder.RenameIndex(
                name: "IX_BillingPlanFeatures_BillingPlanVersionId_ApplicationFeature~",
                table: "BillingPlanFeatures",
                newName: "IX_BillingPlanFeatures_BillingPlanApplicationId_ApplicationFea~");

            migrationBuilder.AddColumn<Guid>(
                name: "ApplicationId",
                table: "BillingPlanFeatures",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddUniqueConstraint(
                name: "AK_ApplicationFeatures_Id_ApplicationId",
                table: "ApplicationFeatures",
                columns: new[] { "Id", "ApplicationId" });

            migrationBuilder.CreateTable(
                name: "BillingPlanApplications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BillingPlanVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingPlanApplications", x => x.Id);
                    table.UniqueConstraint("AK_BillingPlanApplications_Id_ApplicationId", x => new { x.Id, x.ApplicationId });
                    table.ForeignKey(
                        name: "FK_BillingPlanApplications_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingPlanApplications_BillingPlanVersions_BillingPlanVers~",
                        column: x => x.BillingPlanVersionId,
                        principalTable: "BillingPlanVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanFeatures_ApplicationFeatureId_ApplicationId",
                table: "BillingPlanFeatures",
                columns: new[] { "ApplicationFeatureId", "ApplicationId" });

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanFeatures_BillingPlanApplicationId_ApplicationId",
                table: "BillingPlanFeatures",
                columns: new[] { "BillingPlanApplicationId", "ApplicationId" });

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanApplications_ApplicationId",
                table: "BillingPlanApplications",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanApplications_BillingPlanVersionId_ApplicationId",
                table: "BillingPlanApplications",
                columns: new[] { "BillingPlanVersionId", "ApplicationId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_BillingPlanFeatures_ApplicationFeatures_ApplicationFeatureI~",
                table: "BillingPlanFeatures",
                columns: new[] { "ApplicationFeatureId", "ApplicationId" },
                principalTable: "ApplicationFeatures",
                principalColumns: new[] { "Id", "ApplicationId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BillingPlanFeatures_BillingPlanApplications_BillingPlanAppl~",
                table: "BillingPlanFeatures",
                columns: new[] { "BillingPlanApplicationId", "ApplicationId" },
                principalTable: "BillingPlanApplications",
                principalColumns: new[] { "Id", "ApplicationId" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_BillingPlanPresentations_BillingPlanApplications_BillingPla~",
                table: "BillingPlanPresentations",
                column: "BillingPlanApplicationId",
                principalTable: "BillingPlanApplications",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BillingPlanFeatures_ApplicationFeatures_ApplicationFeatureI~",
                table: "BillingPlanFeatures");

            migrationBuilder.DropForeignKey(
                name: "FK_BillingPlanFeatures_BillingPlanApplications_BillingPlanAppl~",
                table: "BillingPlanFeatures");

            migrationBuilder.DropForeignKey(
                name: "FK_BillingPlanPresentations_BillingPlanApplications_BillingPla~",
                table: "BillingPlanPresentations");

            migrationBuilder.DropTable(
                name: "BillingPlanApplications");

            migrationBuilder.DropIndex(
                name: "IX_BillingPlanFeatures_ApplicationFeatureId_ApplicationId",
                table: "BillingPlanFeatures");

            migrationBuilder.DropIndex(
                name: "IX_BillingPlanFeatures_BillingPlanApplicationId_ApplicationId",
                table: "BillingPlanFeatures");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_ApplicationFeatures_Id_ApplicationId",
                table: "ApplicationFeatures");

            migrationBuilder.DropColumn(
                name: "ApplicationId",
                table: "BillingPlanFeatures");

            migrationBuilder.RenameColumn(
                name: "BillingPlanApplicationId",
                table: "BillingPlanPresentations",
                newName: "BillingPlanVersionId");

            migrationBuilder.RenameIndex(
                name: "IX_BillingPlanPresentations_BillingPlanApplicationId",
                table: "BillingPlanPresentations",
                newName: "IX_BillingPlanPresentations_BillingPlanVersionId");

            migrationBuilder.RenameColumn(
                name: "BillingPlanApplicationId",
                table: "BillingPlanFeatures",
                newName: "BillingPlanVersionId");

            migrationBuilder.RenameIndex(
                name: "IX_BillingPlanFeatures_BillingPlanApplicationId_ApplicationFea~",
                table: "BillingPlanFeatures",
                newName: "IX_BillingPlanFeatures_BillingPlanVersionId_ApplicationFeature~");

            migrationBuilder.AddColumn<Guid>(
                name: "ApplicationId",
                table: "BillingPlanPresentations",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<decimal>(
                name: "ExtraUnitAmount",
                table: "BillingPlanFeatures",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanPresentations_ApplicationId",
                table: "BillingPlanPresentations",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPlanFeatures_ApplicationFeatureId",
                table: "BillingPlanFeatures",
                column: "ApplicationFeatureId");

            migrationBuilder.AddForeignKey(
                name: "FK_BillingPlanFeatures_ApplicationFeatures_ApplicationFeatureId",
                table: "BillingPlanFeatures",
                column: "ApplicationFeatureId",
                principalTable: "ApplicationFeatures",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BillingPlanFeatures_BillingPlanVersions_BillingPlanVersionId",
                table: "BillingPlanFeatures",
                column: "BillingPlanVersionId",
                principalTable: "BillingPlanVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_BillingPlanPresentations_Applications_ApplicationId",
                table: "BillingPlanPresentations",
                column: "ApplicationId",
                principalTable: "Applications",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BillingPlanPresentations_BillingPlanVersions_BillingPlanVer~",
                table: "BillingPlanPresentations",
                column: "BillingPlanVersionId",
                principalTable: "BillingPlanVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
