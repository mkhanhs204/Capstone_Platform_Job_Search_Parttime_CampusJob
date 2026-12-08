using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGeneralCriterionPassThreshold : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "general_criterion_pass_threshold",
                table: "candidate_scoring_settings",
                type: "int",
                nullable: false,
                defaultValue: 60);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "general_criterion_pass_threshold",
                table: "candidate_scoring_settings");
        }
    }
}
