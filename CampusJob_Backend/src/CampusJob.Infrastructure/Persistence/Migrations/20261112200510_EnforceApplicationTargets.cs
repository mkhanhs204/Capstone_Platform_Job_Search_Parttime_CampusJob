using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EnforceApplicationTargets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // MySQL DDL is not transactional. Reject legacy inconsistencies before changing any
            // application columns/FKs. A named guard index explains why manual repair is needed;
            // no application, audit, CV or notification record is deleted or rewritten here.
            migrationBuilder.Sql("DROP TEMPORARY TABLE IF EXISTS application_target_preflight;");
            migrationBuilder.Sql("""
                CREATE TEMPORARY TABLE application_target_preflight (
                    guard TINYINT NOT NULL,
                    UNIQUE KEY repair_invalid_or_duplicate_application_targets (guard)
                );
                INSERT INTO application_target_preflight (guard) VALUES (1);
                """);
            migrationBuilder.Sql("""
                INSERT INTO application_target_preflight (guard)
                SELECT 1 WHERE
                    EXISTS (
                        SELECT 1 FROM applications AS a JOIN jobs AS j ON j.id = a.job_id
                        WHERE NOT (
                            (j.job_type = 'SPECIFIC_SHIFT' AND a.job_time_slot_id IS NOT NULL AND a.job_recurring_shift_id IS NULL)
                            OR (j.job_type = 'RECURRING_PARTTIME' AND a.job_time_slot_id IS NULL AND a.job_recurring_shift_id IS NOT NULL)
                            OR (j.job_type = 'PROJECT_DEADLINE' AND a.job_time_slot_id IS NULL AND a.job_recurring_shift_id IS NULL)
                        )
                    )
                    OR EXISTS (
                        SELECT 1 FROM applications AS a JOIN job_recurring_shifts AS r ON r.id = a.job_recurring_shift_id
                        WHERE a.job_id <> r.job_id
                    )
                    OR EXISTS (
                        SELECT 1 FROM applications WHERE job_recurring_shift_id IS NOT NULL
                        GROUP BY jobseeker_id, job_recurring_shift_id HAVING COUNT(*) > 1
                    )
                    OR EXISTS (
                        SELECT 1 FROM applications WHERE job_time_slot_id IS NULL AND job_recurring_shift_id IS NULL
                        GROUP BY jobseeker_id, job_id HAVING COUNT(*) > 1
                    );
                """);
            migrationBuilder.Sql("DROP TEMPORARY TABLE application_target_preflight;");

            migrationBuilder.DropForeignKey(
                name: "fk_app_recurring_shift",
                table: "applications");

            migrationBuilder.AddColumn<long>(
                name: "project_job_id",
                table: "applications",
                type: "bigint",
                nullable: true,
                computedColumnSql: "CASE WHEN job_time_slot_id IS NULL AND job_recurring_shift_id IS NULL THEN job_id ELSE NULL END",
                stored: true);

            migrationBuilder.AddUniqueConstraint(
                name: "uq_recurring_shift_id_job",
                table: "job_recurring_shifts",
                columns: new[] { "id", "job_id" });

            migrationBuilder.CreateIndex(
                name: "IX_applications_job_recurring_shift_id_job_id",
                table: "applications",
                columns: new[] { "job_recurring_shift_id", "job_id" });

            migrationBuilder.CreateIndex(
                name: "uq_app_jobseeker_project",
                table: "applications",
                columns: new[] { "jobseeker_id", "project_job_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_app_jobseeker_recurring",
                table: "applications",
                columns: new[] { "jobseeker_id", "job_recurring_shift_id" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "chk_application_single_target",
                table: "applications",
                sql: "job_time_slot_id IS NULL OR job_recurring_shift_id IS NULL");

            migrationBuilder.AddForeignKey(
                name: "fk_app_recurring_shift",
                table: "applications",
                columns: new[] { "job_recurring_shift_id", "job_id" },
                principalTable: "job_recurring_shifts",
                principalColumns: new[] { "id", "job_id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_app_recurring_shift",
                table: "applications");

            migrationBuilder.DropUniqueConstraint(
                name: "uq_recurring_shift_id_job",
                table: "job_recurring_shifts");

            migrationBuilder.DropIndex(
                name: "IX_applications_job_recurring_shift_id_job_id",
                table: "applications");

            migrationBuilder.DropIndex(
                name: "uq_app_jobseeker_project",
                table: "applications");

            migrationBuilder.DropIndex(
                name: "uq_app_jobseeker_recurring",
                table: "applications");

            migrationBuilder.DropCheckConstraint(
                name: "chk_application_single_target",
                table: "applications");

            migrationBuilder.DropColumn(
                name: "project_job_id",
                table: "applications");

            migrationBuilder.AddForeignKey(
                name: "fk_app_recurring_shift",
                table: "applications",
                column: "job_recurring_shift_id",
                principalTable: "job_recurring_shifts",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
