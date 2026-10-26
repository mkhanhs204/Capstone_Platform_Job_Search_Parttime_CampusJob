using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UseUniqueBackupNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Validate existing names before removing the old request metadata.
            migrationBuilder.CreateIndex(
                name: "ux_backup_name",
                table: "backup_records",
                column: "backup_name",
                unique: true);

            migrationBuilder.DropIndex(
                name: "ux_backup_request_actor",
                table: "backup_records");

            migrationBuilder.DropColumn(
                name: "request_id",
                table: "backup_records");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "request_id",
                table: "backup_records",
                type: "varchar(32)",
                maxLength: 32,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "ux_backup_request_actor",
                table: "backup_records",
                columns: new[] { "requested_by_user_id", "request_id" },
                unique: true);

            migrationBuilder.DropIndex(
                name: "ux_backup_name",
                table: "backup_records");
        }
    }
}
