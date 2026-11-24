using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemovePackageExpiredQuotaLedgerReason : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "reason",
                table: "recruiter_quota_ledger",
                type: "enum('PACKAGE_PURCHASE','JOB_POSTED')",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "enum('PACKAGE_PURCHASE','JOB_POSTED','PACKAGE_EXPIRED')")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "reason",
                table: "recruiter_quota_ledger",
                type: "enum('PACKAGE_PURCHASE','JOB_POSTED','PACKAGE_EXPIRED')",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "enum('PACKAGE_PURCHASE','JOB_POSTED')")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }
    }
}
