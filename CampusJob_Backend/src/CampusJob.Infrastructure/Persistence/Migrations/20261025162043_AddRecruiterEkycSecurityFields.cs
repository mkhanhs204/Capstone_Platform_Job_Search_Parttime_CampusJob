using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRecruiterEkycSecurityFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "cccd_expiry_date",
                table: "recruiter",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "citizen_id_encrypted",
                table: "recruiter",
                type: "varchar(255)",
                maxLength: 255,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "citizen_id_hash",
                table: "recruiter",
                type: "varchar(64)",
                maxLength: 64,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "citizen_id_masked",
                table: "recruiter",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<decimal>(
                name: "face_match_score",
                table: "recruiter",
                type: "decimal(5,2)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "privacy_consent_at",
                table: "recruiter",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "verified_at",
                table: "recruiter",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "verified_full_name",
                table: "recruiter",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "uq_recruiter_citizen_id_hash",
                table: "recruiter",
                column: "citizen_id_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "uq_recruiter_citizen_id_hash",
                table: "recruiter");

            migrationBuilder.DropColumn(
                name: "cccd_expiry_date",
                table: "recruiter");

            migrationBuilder.DropColumn(
                name: "citizen_id_encrypted",
                table: "recruiter");

            migrationBuilder.DropColumn(
                name: "citizen_id_hash",
                table: "recruiter");

            migrationBuilder.DropColumn(
                name: "citizen_id_masked",
                table: "recruiter");

            migrationBuilder.DropColumn(
                name: "face_match_score",
                table: "recruiter");

            migrationBuilder.DropColumn(
                name: "privacy_consent_at",
                table: "recruiter");

            migrationBuilder.DropColumn(
                name: "verified_at",
                table: "recruiter");

            migrationBuilder.DropColumn(
                name: "verified_full_name",
                table: "recruiter");
        }
    }
}
