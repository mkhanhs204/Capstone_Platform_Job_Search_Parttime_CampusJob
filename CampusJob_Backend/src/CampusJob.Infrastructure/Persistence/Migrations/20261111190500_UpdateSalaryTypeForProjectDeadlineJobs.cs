using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UpdateSalaryTypeForProjectDeadlineJobs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE jobs SET salary_type = 'PROJECT' WHERE job_type = 'PROJECT_DEADLINE';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE jobs SET salary_type = 'DAILY' WHERE job_type = 'PROJECT_DEADLINE' AND salary_type = 'PROJECT';");
        }
    }
}
