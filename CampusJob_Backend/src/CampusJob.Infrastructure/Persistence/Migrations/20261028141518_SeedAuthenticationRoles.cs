using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeedAuthenticationRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Resolve role IDs by name; preserve existing role IDs and user associations.
            migrationBuilder.Sql("""
                INSERT INTO `roles` (`name`)
                SELECT seed.`name`
                FROM (
                    SELECT 'ADMIN' AS `name`
                    UNION ALL SELECT 'MANAGER'
                    UNION ALL SELECT 'JOBSEEKER'
                    UNION ALL SELECT 'RECRUITER'
                ) AS seed
                WHERE NOT EXISTS (
                    SELECT 1 FROM `roles` AS existing WHERE existing.`name` = seed.`name`
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Keep reference roles when rolling back: accounts may already reference them.
        }
    }
}
