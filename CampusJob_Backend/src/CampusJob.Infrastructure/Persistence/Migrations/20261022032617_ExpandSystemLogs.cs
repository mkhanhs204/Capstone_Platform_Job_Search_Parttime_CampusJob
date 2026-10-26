using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExpandSystemLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<DateTime>(
                name: "created_at",
                table: "system_logs",
                type: "datetime(3)",
                nullable: false,
                defaultValueSql: "CURRENT_TIMESTAMP(3)",
                oldClrType: typeof(DateTime),
                oldType: "datetime",
                oldDefaultValueSql: "CURRENT_TIMESTAMP");

            migrationBuilder.AddColumn<string>(
                name: "actor_display_name",
                table: "system_logs",
                type: "varchar(255)",
                maxLength: 255,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "category",
                table: "system_logs",
                type: "enum('AUTHENTICATION','DATA_CHANGE','SYSTEM','SECURITY')",
                nullable: false,
                defaultValue: "SYSTEM")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "details_json",
                table: "system_logs",
                type: "json",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<long>(
                name: "duration_milliseconds",
                table: "system_logs",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "level",
                table: "system_logs",
                type: "enum('INFORMATION','WARNING','ERROR','CRITICAL')",
                nullable: false,
                defaultValue: "INFORMATION")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "message",
                table: "system_logs",
                type: "varchar(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "request_method",
                table: "system_logs",
                type: "varchar(10)",
                maxLength: 10,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "request_path",
                table: "system_logs",
                type: "varchar(2048)",
                maxLength: 2048,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "source",
                table: "system_logs",
                type: "varchar(150)",
                maxLength: 150,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "status_code",
                table: "system_logs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "trace_id",
                table: "system_logs",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "idx_system_log_actor_created",
                table: "system_logs",
                columns: new[] { "actor_user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "idx_system_log_category_created",
                table: "system_logs",
                columns: new[] { "category", "created_at" });

            migrationBuilder.CreateIndex(
                name: "idx_system_log_created_id",
                table: "system_logs",
                columns: new[] { "created_at", "id" });

            migrationBuilder.CreateIndex(
                name: "idx_system_log_event_created",
                table: "system_logs",
                columns: new[] { "event_type", "created_at" });

            migrationBuilder.CreateIndex(
                name: "idx_system_log_level_created",
                table: "system_logs",
                columns: new[] { "level", "created_at" });

            migrationBuilder.CreateIndex(
                name: "idx_system_log_trace",
                table: "system_logs",
                column: "trace_id");

            migrationBuilder.AddCheckConstraint(
                name: "chk_system_log_duration",
                table: "system_logs",
                sql: "duration_milliseconds IS NULL OR duration_milliseconds >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "chk_system_log_status_code",
                table: "system_logs",
                sql: "status_code IS NULL OR status_code BETWEEN 100 AND 599");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "idx_system_log_actor_created",
                table: "system_logs");

            migrationBuilder.DropIndex(
                name: "idx_system_log_category_created",
                table: "system_logs");

            migrationBuilder.DropIndex(
                name: "idx_system_log_created_id",
                table: "system_logs");

            migrationBuilder.DropIndex(
                name: "idx_system_log_event_created",
                table: "system_logs");

            migrationBuilder.DropIndex(
                name: "idx_system_log_level_created",
                table: "system_logs");

            migrationBuilder.DropIndex(
                name: "idx_system_log_trace",
                table: "system_logs");

            migrationBuilder.DropCheckConstraint(
                name: "chk_system_log_duration",
                table: "system_logs");

            migrationBuilder.DropCheckConstraint(
                name: "chk_system_log_status_code",
                table: "system_logs");

            migrationBuilder.DropColumn(
                name: "actor_display_name",
                table: "system_logs");

            migrationBuilder.DropColumn(
                name: "category",
                table: "system_logs");

            migrationBuilder.DropColumn(
                name: "details_json",
                table: "system_logs");

            migrationBuilder.DropColumn(
                name: "duration_milliseconds",
                table: "system_logs");

            migrationBuilder.DropColumn(
                name: "level",
                table: "system_logs");

            migrationBuilder.DropColumn(
                name: "message",
                table: "system_logs");

            migrationBuilder.DropColumn(
                name: "request_method",
                table: "system_logs");

            migrationBuilder.DropColumn(
                name: "request_path",
                table: "system_logs");

            migrationBuilder.DropColumn(
                name: "source",
                table: "system_logs");

            migrationBuilder.DropColumn(
                name: "status_code",
                table: "system_logs");

            migrationBuilder.DropColumn(
                name: "trace_id",
                table: "system_logs");

            migrationBuilder.AlterColumn<DateTime>(
                name: "created_at",
                table: "system_logs",
                type: "datetime",
                nullable: false,
                defaultValueSql: "CURRENT_TIMESTAMP",
                oldClrType: typeof(DateTime),
                oldType: "datetime(3)",
                oldDefaultValueSql: "CURRENT_TIMESTAMP(3)");
        }
    }
}
