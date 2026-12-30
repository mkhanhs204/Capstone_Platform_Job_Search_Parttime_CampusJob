using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddShiftPairs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "shift_pairs",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    jobseeker_id = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    primary_application_id = table.Column<long>(type: "bigint", nullable: false),
                    secondary_application_id = table.Column<long>(type: "bigint", nullable: false),
                    rest_minutes = table.Column<int>(type: "int", nullable: false, defaultValue: 15),
                    secondary_reminder_enabled = table.Column<bool>(type: "tinyint(1)", nullable: false, defaultValue: false),
                    primary_leave_at = table.Column<DateTime>(type: "datetime", nullable: true),
                    secondary_leave_at = table.Column<DateTime>(type: "datetime", nullable: true),
                    primary_outcome_notified_at = table.Column<DateTime>(type: "datetime", nullable: true),
                    secondary_outcome_notified_at = table.Column<DateTime>(type: "datetime", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at = table.Column<DateTime>(type: "datetime", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_shift_pairs", x => x.id);
                    table.CheckConstraint("chk_shift_pair_rest", "rest_minutes IN (0, 15, 30, 60)");
                    table.ForeignKey(
                        name: "fk_shift_pair_primary",
                        column: x => x.primary_application_id,
                        principalTable: "applications",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_shift_pair_secondary",
                        column: x => x.secondary_application_id,
                        principalTable: "applications",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_shift_pair_seeker",
                        column: x => x.jobseeker_id,
                        principalTable: "jobseeker",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "idx_shift_pair_primary",
                table: "shift_pairs",
                column: "primary_application_id");

            migrationBuilder.CreateIndex(
                name: "idx_shift_pair_seeker",
                table: "shift_pairs",
                column: "jobseeker_id");

            migrationBuilder.CreateIndex(
                name: "uq_shift_pair_secondary",
                table: "shift_pairs",
                column: "secondary_application_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "shift_pairs");
        }
    }
}
