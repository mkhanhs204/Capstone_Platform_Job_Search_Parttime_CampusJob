using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddJobRejectionWarningAndQuotaRefund : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "reason",
                table: "recruiter_quota_ledger",
                type: "enum('PACKAGE_PURCHASE','JOB_POSTED','PACKAGE_EXPIRED','JOB_REJECTED_REFUND')",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "enum('PACKAGE_PURCHASE','JOB_POSTED','PACKAGE_EXPIRED')")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "job_rejection_warning_count",
                table: "recruiter",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "job_rejection_warning_count",
                table: "recruiter");

            migrationBuilder.AlterColumn<string>(
                name: "reason",
                table: "recruiter_quota_ledger",
                type: "enum('PACKAGE_PURCHASE','JOB_POSTED','PACKAGE_EXPIRED')",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "enum('PACKAGE_PURCHASE','JOB_POSTED','PACKAGE_EXPIRED','JOB_REJECTED_REFUND')")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }
    }
}
