using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddJobTypesAndRecurringShifts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "deadline",
                table: "jobs",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_remote",
                table: "jobs",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "job_type",
                table: "jobs",
                type: "varchar(30)",
                nullable: false,
                defaultValue: "SPECIFIC_SHIFT")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "vacancies",
                table: "jobs",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AlterColumn<long>(
                name: "job_time_slot_id",
                table: "applications",
                type: "bigint",
                nullable: true,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AddColumn<long>(
                name: "job_recurring_shift_id",
                table: "applications",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "job_recurring_shifts",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    job_id = table.Column<long>(type: "bigint", nullable: false),
                    shift_name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    days_of_week = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    start_time = table.Column<TimeSpan>(type: "time", nullable: false),
                    end_time = table.Column<TimeSpan>(type: "time", nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    vacancies = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    min_commitment_months = table.Column<int>(type: "int", nullable: true),
                    created_at_utc = table.Column<DateTime>(type: "datetime", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_job_recurring_shifts", x => x.id);
                    table.ForeignKey(
                        name: "fk_recurring_shifts_job",
                        column: x => x.job_id,
                        principalTable: "jobs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "idx_app_recurring_shift_id",
                table: "applications",
                column: "job_recurring_shift_id");

            migrationBuilder.CreateIndex(
                name: "idx_recurring_shifts_job_id",
                table: "job_recurring_shifts",
                column: "job_id");

            migrationBuilder.AddForeignKey(
                name: "fk_app_recurring_shift",
                table: "applications",
                column: "job_recurring_shift_id",
                principalTable: "job_recurring_shifts",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_app_recurring_shift",
                table: "applications");

            migrationBuilder.DropTable(
                name: "job_recurring_shifts");

            migrationBuilder.DropIndex(
                name: "idx_app_recurring_shift_id",
                table: "applications");

            migrationBuilder.DropColumn(
                name: "deadline",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "is_remote",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "job_type",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "vacancies",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "job_recurring_shift_id",
                table: "applications");

            migrationBuilder.AlterColumn<long>(
                name: "job_time_slot_id",
                table: "applications",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);
        }
    }
}
