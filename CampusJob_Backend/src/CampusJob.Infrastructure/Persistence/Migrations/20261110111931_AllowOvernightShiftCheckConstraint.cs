using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AllowOvernightShiftCheckConstraint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "chk_shift_time",
                table: "job_time_slots");

            migrationBuilder.AddCheckConstraint(
                name: "chk_shift_time",
                table: "job_time_slots",
                sql: "start_time <> end_time");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "chk_shift_time",
                table: "job_time_slots");

            migrationBuilder.AddCheckConstraint(
                name: "chk_shift_time",
                table: "job_time_slots",
                sql: "start_time < end_time");
        }
    }
}
