using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAiScreeningConsent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ai_consent_at",
                table: "applications",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ai_consent_version",
                table: "applications",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "status",
                table: "ai_screening_tasks",
                type: "enum('PENDING','PROCESSING','COMPLETED','FAILED','MANUAL_REVIEW')",
                nullable: false,
                defaultValue: "PENDING",
                oldClrType: typeof(string),
                oldType: "enum('PENDING','PROCESSING','COMPLETED','FAILED')",
                oldDefaultValue: "PENDING")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ai_consent_at",
                table: "applications");

            migrationBuilder.DropColumn(
                name: "ai_consent_version",
                table: "applications");

            // The old enum has no MANUAL_REVIEW, so narrowing it would fail while such rows exist.
            migrationBuilder.Sql("UPDATE `ai_screening_tasks` SET `status` = 'FAILED' WHERE `status` = 'MANUAL_REVIEW';");

            migrationBuilder.AlterColumn<string>(
                name: "status",
                table: "ai_screening_tasks",
                type: "enum('PENDING','PROCESSING','COMPLETED','FAILED')",
                nullable: false,
                defaultValue: "PENDING",
                oldClrType: typeof(string),
                oldType: "enum('PENDING','PROCESSING','COMPLETED','FAILED','MANUAL_REVIEW')",
                oldDefaultValue: "PENDING")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }
    }
}
