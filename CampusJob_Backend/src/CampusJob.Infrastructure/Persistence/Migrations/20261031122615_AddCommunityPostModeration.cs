using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCommunityPostModeration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ai_confidence_score",
                table: "posts",
                type: "decimal(5,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ai_moderation_result_json",
                table: "posts",
                type: "json",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "moderation_status",
                table: "posts",
                type: "enum('NOT_ANALYZED','PASSED','FLAGGED','PENDING_REVIEW','HIDDEN')",
                nullable: false,
                defaultValue: "NOT_ANALYZED")
                .Annotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ai_confidence_score",
                table: "posts");

            migrationBuilder.DropColumn(
                name: "ai_moderation_result_json",
                table: "posts");

            migrationBuilder.DropColumn(
                name: "moderation_status",
                table: "posts");
        }
    }
}
