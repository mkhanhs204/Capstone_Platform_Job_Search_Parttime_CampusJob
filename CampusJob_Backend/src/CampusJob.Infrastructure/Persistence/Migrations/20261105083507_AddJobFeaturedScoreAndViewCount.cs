using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddJobFeaturedScoreAndViewCount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "featured_score",
                table: "jobs",
                type: "double",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<DateTime>(
                name: "featured_score_updated_at",
                table: "jobs",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "view_count",
                table: "jobs",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "idx_report_target_status",
                table: "report",
                columns: new[] { "target_type", "target_id", "status" });

            migrationBuilder.CreateIndex(
                name: "idx_jobs_featured_score",
                table: "jobs",
                column: "featured_score");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "idx_report_target_status",
                table: "report");

            migrationBuilder.DropIndex(
                name: "idx_jobs_featured_score",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "featured_score",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "featured_score_updated_at",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "view_count",
                table: "jobs");
        }
    }
}
