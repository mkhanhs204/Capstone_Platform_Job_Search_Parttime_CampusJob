using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MoveModerationWarningsToUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "warning_count",
                table: "users",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "next_warning_decay_at",
                table: "users",
                type: "datetime(6)",
                nullable: true);

            // Only direct rejections with an explicit warning changed the legacy counter.
            // For accounts without a surviving receipt, give the full three-day interval.
            migrationBuilder.Sql("""
                UPDATE users AS u
                INNER JOIN recruiter AS r ON r.id = u.id
                LEFT JOIN (
                    SELECT user_id, MAX(created_at) AS warned_at
                    FROM notification
                    WHERE source_event_type = 'JOB_MOD_REJECTED' AND LOWER(title) LIKE '%cảnh cáo%'
                    GROUP BY user_id
                ) AS n ON n.user_id = u.id
                SET u.warning_count = r.job_rejection_warning_count,
                    u.next_warning_decay_at = DATE_ADD(COALESCE(n.warned_at, UTC_TIMESTAMP(6)), INTERVAL 3 DAY)
                WHERE r.job_rejection_warning_count > 0;
                """);

            migrationBuilder.CreateIndex(
                name: "idx_users_warning_decay",
                table: "users",
                column: "next_warning_decay_at");

            migrationBuilder.DropColumn(
                name: "job_rejection_warning_count",
                table: "recruiter");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "job_rejection_warning_count",
                table: "recruiter",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql("""
                UPDATE recruiter AS r
                INNER JOIN users AS u ON u.id = r.id
                SET r.job_rejection_warning_count = u.warning_count
                WHERE u.warning_count <> 0;
                """);

            migrationBuilder.DropColumn(
                name: "warning_count",
                table: "users");

            migrationBuilder.DropIndex(name: "idx_users_warning_decay", table: "users");
            migrationBuilder.DropColumn(name: "next_warning_decay_at", table: "users");
        }
    }
}
