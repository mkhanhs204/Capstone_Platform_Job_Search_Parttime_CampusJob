using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDailyAnalyticsSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "daily_analytics_snapshots",
                columns: table => new
                {
                    stats_date = table.Column<DateOnly>(type: "date", nullable: false),
                    jobs_created = table.Column<long>(type: "bigint", nullable: false),
                    reports_created = table.Column<long>(type: "bigint", nullable: false),
                    calculated_at_utc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_analytics_snapshots", x => x.stats_date);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "idx_report_created_at",
                table: "report",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "idx_jobs_created_at",
                table: "jobs",
                column: "created_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "daily_analytics_snapshots");

            migrationBuilder.DropIndex(
                name: "idx_report_created_at",
                table: "report");

            migrationBuilder.DropIndex(
                name: "idx_jobs_created_at",
                table: "jobs");
        }
    }
}
