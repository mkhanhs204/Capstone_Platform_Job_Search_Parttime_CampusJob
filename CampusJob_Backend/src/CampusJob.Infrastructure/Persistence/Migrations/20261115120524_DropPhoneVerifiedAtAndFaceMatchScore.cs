using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DropPhoneVerifiedAtAndFaceMatchScore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "phone_verified_at",
                table: "users");

            migrationBuilder.DropColumn(
                name: "face_match_score",
                table: "recruiter");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "phone_verified_at",
                table: "users",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "face_match_score",
                table: "recruiter",
                type: "decimal(5,2)",
                nullable: true);
        }
    }
}
