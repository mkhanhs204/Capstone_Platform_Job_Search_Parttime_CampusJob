using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddManualBackupMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "status",
                table: "backup_records",
                type: "enum('CREATING','COMPLETED','FAILED','DELETED','QUEUED')",
                nullable: false,
                defaultValue: "CREATING",
                oldClrType: typeof(string),
                oldType: "enum('CREATING','COMPLETED','FAILED','DELETED')",
                oldDefaultValue: "CREATING")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "attempt_count",
                table: "backup_records",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "completed_at",
                table: "backup_records",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "error_message",
                table: "backup_records",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "execution_token",
                table: "backup_records",
                type: "varchar(32)",
                maxLength: 32,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "lease_until",
                table: "backup_records",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "reason",
                table: "backup_records",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "request_id",
                table: "backup_records",
                type: "varchar(32)",
                maxLength: 32,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "requested_by_user_id",
                table: "backup_records",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "sha256",
                table: "backup_records",
                type: "varchar(64)",
                maxLength: 64,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<long>(
                name: "size_bytes",
                table: "backup_records",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "started_at",
                table: "backup_records",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "storage_key",
                table: "backup_records",
                type: "varchar(255)",
                maxLength: 255,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "idx_backup_status_id",
                table: "backup_records",
                columns: new[] { "status", "id" });

            migrationBuilder.CreateIndex(
                name: "ux_backup_request_actor",
                table: "backup_records",
                columns: new[] { "requested_by_user_id", "request_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The previous schema cannot represent queued work.
            migrationBuilder.Sql("UPDATE `backup_records` SET `status` = 'FAILED' WHERE `status` = 'QUEUED';");

            migrationBuilder.DropIndex(
                name: "idx_backup_status_id",
                table: "backup_records");

            migrationBuilder.DropIndex(
                name: "ux_backup_request_actor",
                table: "backup_records");

            migrationBuilder.DropColumn(
                name: "attempt_count",
                table: "backup_records");

            migrationBuilder.DropColumn(
                name: "completed_at",
                table: "backup_records");

            migrationBuilder.DropColumn(
                name: "error_message",
                table: "backup_records");

            migrationBuilder.DropColumn(
                name: "execution_token",
                table: "backup_records");

            migrationBuilder.DropColumn(
                name: "lease_until",
                table: "backup_records");

            migrationBuilder.DropColumn(
                name: "reason",
                table: "backup_records");

            migrationBuilder.DropColumn(
                name: "request_id",
                table: "backup_records");

            migrationBuilder.DropColumn(
                name: "requested_by_user_id",
                table: "backup_records");

            migrationBuilder.DropColumn(
                name: "sha256",
                table: "backup_records");

            migrationBuilder.DropColumn(
                name: "size_bytes",
                table: "backup_records");

            migrationBuilder.DropColumn(
                name: "started_at",
                table: "backup_records");

            migrationBuilder.DropColumn(
                name: "storage_key",
                table: "backup_records");

            migrationBuilder.AlterColumn<string>(
                name: "status",
                table: "backup_records",
                type: "enum('CREATING','COMPLETED','FAILED','DELETED')",
                nullable: false,
                defaultValue: "CREATING",
                oldClrType: typeof(string),
                oldType: "enum('CREATING','COMPLETED','FAILED','DELETED','QUEUED')",
                oldDefaultValue: "CREATING")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }
    }
}
