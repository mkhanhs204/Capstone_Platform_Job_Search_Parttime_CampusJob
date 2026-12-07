using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCandidateScoringSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "candidate_scoring_settings",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false),
                    required_weight = table.Column<int>(type: "int", nullable: false),
                    preferred_weight = table.Column<int>(type: "int", nullable: false),
                    priority_review_threshold = table.Column<int>(type: "int", nullable: false),
                    enforce_required_criteria = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_candidate_scoring_settings", x => x.id);
                    table.CheckConstraint("chk_candidate_scoring_singleton", "id = 1");
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.InsertData(
                table: "candidate_scoring_settings",
                columns: new[] { "id", "enforce_required_criteria", "preferred_weight", "priority_review_threshold", "required_weight" },
                values: new object[] { 1, true, 1, 70, 2 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "candidate_scoring_settings");
        }
    }
}
