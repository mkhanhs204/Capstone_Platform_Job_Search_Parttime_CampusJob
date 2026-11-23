using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HardenJobAndRecurringShiftSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                UPDATE jobs
                SET salary = CASE salary_type
                    WHEN 'SHIFT' THEN 50000
                    WHEN 'DAILY' THEN 100000
                    WHEN 'MONTHLY' THEN 1000000
                    WHEN 'PROJECT' THEN 50000
                    ELSE 10000
                END
                WHERE salary IS NULL;
            ");

            migrationBuilder.AlterColumn<decimal>(
                name: "salary",
                table: "jobs",
                type: "decimal(12,2)",
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "decimal(12,2)",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "idx_jobs_status_expired",
                table: "jobs",
                columns: new[] { "job_status", "expired_at" });

            migrationBuilder.AddCheckConstraint(
                name: "chk_recurring_shift_dates",
                table: "job_recurring_shifts",
                sql: "start_date <= end_date");

            migrationBuilder.AddCheckConstraint(
                name: "chk_recurring_shift_time",
                table: "job_recurring_shifts",
                sql: "start_time <> end_time");

            migrationBuilder.AddCheckConstraint(
                name: "chk_recurring_shift_vacancies",
                table: "job_recurring_shifts",
                sql: "vacancies > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "idx_jobs_status_expired",
                table: "jobs");

            migrationBuilder.DropCheckConstraint(
                name: "chk_recurring_shift_dates",
                table: "job_recurring_shifts");

            migrationBuilder.DropCheckConstraint(
                name: "chk_recurring_shift_time",
                table: "job_recurring_shifts");

            migrationBuilder.DropCheckConstraint(
                name: "chk_recurring_shift_vacancies",
                table: "job_recurring_shifts");

            migrationBuilder.AlterColumn<decimal>(
                name: "salary",
                table: "jobs",
                type: "decimal(12,2)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(12,2)");
        }
    }
}
