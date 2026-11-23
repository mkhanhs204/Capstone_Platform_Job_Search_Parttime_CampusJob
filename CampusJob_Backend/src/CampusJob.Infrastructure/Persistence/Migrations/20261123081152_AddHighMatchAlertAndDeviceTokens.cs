using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHighMatchAlertAndDeviceTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "push_delivered_at",
                table: "notification_outbox",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payload",
                table: "notification",
                type: "json",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "high_match_alert_enabled",
                table: "jobseeker_preferences",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "high_match_alert_threshold",
                table: "jobseeker_preferences",
                type: "int",
                nullable: false,
                defaultValue: 80);

            migrationBuilder.CreateTable(
                name: "high_match_alert_deliveries",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    jobseeker_id = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    job_id = table.Column<long>(type: "bigint", nullable: false),
                    match_score = table.Column<decimal>(type: "decimal(5,2)", nullable: false),
                    notification_id = table.Column<long>(type: "bigint", nullable: true),
                    alerted_at = table.Column<DateTime>(type: "datetime", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_high_match_alert_deliveries", x => x.id);
                    table.ForeignKey(
                        name: "fk_high_match_alert_job",
                        column: x => x.job_id,
                        principalTable: "jobs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_high_match_alert_js",
                        column: x => x.jobseeker_id,
                        principalTable: "jobseeker",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_high_match_alert_notif",
                        column: x => x.notification_id,
                        principalTable: "notification",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "user_device_tokens",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    user_id = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    device_token = table.Column<string>(type: "varchar(512)", maxLength: 512, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    platform = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "android")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    device_id = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    is_active = table.Column<bool>(type: "tinyint(1)", nullable: false, defaultValue: true),
                    last_seen_at = table.Column<DateTime>(type: "datetime", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    created_at = table.Column<DateTime>(type: "datetime", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_device_tokens", x => x.id);
                    table.ForeignKey(
                        name: "fk_user_device_tokens_user",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_high_match_alert_deliveries_job_id",
                table: "high_match_alert_deliveries",
                column: "job_id");

            migrationBuilder.CreateIndex(
                name: "IX_high_match_alert_deliveries_notification_id",
                table: "high_match_alert_deliveries",
                column: "notification_id");

            migrationBuilder.CreateIndex(
                name: "uq_high_match_alert_seeker_job",
                table: "high_match_alert_deliveries",
                columns: new[] { "jobseeker_id", "job_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_user_device_tokens_user_active",
                table: "user_device_tokens",
                columns: new[] { "user_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "uq_user_device_tokens_token",
                table: "user_device_tokens",
                column: "device_token",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "high_match_alert_deliveries");

            migrationBuilder.DropTable(
                name: "user_device_tokens");

            migrationBuilder.DropColumn(
                name: "push_delivered_at",
                table: "notification_outbox");

            migrationBuilder.DropColumn(
                name: "payload",
                table: "notification");

            migrationBuilder.DropColumn(
                name: "high_match_alert_enabled",
                table: "jobseeker_preferences");

            migrationBuilder.DropColumn(
                name: "high_match_alert_threshold",
                table: "jobseeker_preferences");
        }
    }
}
