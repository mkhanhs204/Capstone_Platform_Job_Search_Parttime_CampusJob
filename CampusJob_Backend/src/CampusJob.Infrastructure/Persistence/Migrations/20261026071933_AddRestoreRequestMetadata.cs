using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRestoreRequestMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "status",
                table: "restore_history",
                type: "enum('RUNNING','COMPLETED','FAILED','QUEUED')",
                nullable: false,
                defaultValue: "QUEUED",
                oldClrType: typeof(string),
                oldType: "enum('RUNNING','COMPLETED','FAILED')",
                oldDefaultValue: "RUNNING")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<DateTime>(
                name: "started_at",
                table: "restore_history",
                type: "datetime(6)",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "datetime",
                oldDefaultValueSql: "CURRENT_TIMESTAMP");

            migrationBuilder.AddColumn<DateTime>(
                name: "completed_at",
                table: "restore_history",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "error_message",
                table: "restore_history",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "reason",
                table: "restore_history",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "requested_at",
                table: "restore_history",
                type: "datetime(6)",
                nullable: true);

            // Preserve the known timestamp of existing restore history.
            migrationBuilder.Sql("UPDATE `restore_history` SET `requested_at` = COALESCE(`started_at`, UTC_TIMESTAMP(6)) WHERE `requested_at` IS NULL;");

            migrationBuilder.AlterColumn<DateTime>(
                name: "requested_at",
                table: "restore_history",
                type: "datetime(6)",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "datetime(6)",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "requested_by_user_id",
                table: "restore_history",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "target_database",
                table: "restore_history",
                type: "varchar(64)",
                maxLength: 64,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "idx_restore_status_id",
                table: "restore_history",
                columns: new[] { "status", "id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The old schema has no queued state and requires a start timestamp.
            migrationBuilder.Sql("UPDATE `restore_history` SET `status` = 'FAILED' WHERE `status` = 'QUEUED';");
            migrationBuilder.Sql("UPDATE `restore_history` SET `started_at` = `requested_at` WHERE `started_at` IS NULL;");

            migrationBuilder.DropIndex(
                name: "idx_restore_status_id",
                table: "restore_history");

            migrationBuilder.DropColumn(
                name: "completed_at",
                table: "restore_history");

            migrationBuilder.DropColumn(
                name: "error_message",
                table: "restore_history");

            migrationBuilder.DropColumn(
                name: "reason",
                table: "restore_history");

            migrationBuilder.DropColumn(
                name: "requested_at",
                table: "restore_history");

            migrationBuilder.DropColumn(
                name: "requested_by_user_id",
                table: "restore_history");

            migrationBuilder.DropColumn(
                name: "target_database",
                table: "restore_history");

            migrationBuilder.AlterColumn<string>(
                name: "status",
                table: "restore_history",
                type: "enum('RUNNING','COMPLETED','FAILED')",
                nullable: false,
                defaultValue: "RUNNING",
                oldClrType: typeof(string),
                oldType: "enum('RUNNING','COMPLETED','FAILED','QUEUED')",
                oldDefaultValue: "QUEUED")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<DateTime>(
                name: "started_at",
                table: "restore_history",
                type: "datetime",
                nullable: false,
                defaultValueSql: "CURRENT_TIMESTAMP",
                oldClrType: typeof(DateTime),
                oldType: "datetime(6)",
                oldNullable: true);
        }
    }
}
