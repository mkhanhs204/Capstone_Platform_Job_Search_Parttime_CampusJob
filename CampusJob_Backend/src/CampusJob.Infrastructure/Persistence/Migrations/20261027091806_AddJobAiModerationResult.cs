using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddJobAiModerationResult : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ai_moderation_result_json",
                table: "jobs",
                type: "json",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ai_moderation_result_json",
                table: "jobs");
        }
    }
}
