using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LinkNotificationOutboxEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "event_key",
                table: "notification_outbox",
                type: "varchar(160)",
                maxLength: 160,
                nullable: false,
                collation: "utf8mb4_bin",
                oldClrType: typeof(string),
                oldType: "varchar(160)",
                oldMaxLength: 160)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "claim_token",
                table: "notification_outbox",
                type: "varchar(64)",
                maxLength: 64,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "claimed_until",
                table: "notification_outbox",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "content",
                table: "notification_outbox",
                type: "text",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<long>(
                name: "notification_id",
                table: "notification_outbox",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "notification_type",
                table: "notification_outbox",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "payload_version",
                table: "notification_outbox",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "title",
                table: "notification_outbox",
                type: "varchar(255)",
                maxLength: 255,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<long>(
                name: "source_application_id",
                table: "notification",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source_event_key",
                table: "notification",
                type: "varchar(160)",
                maxLength: 160,
                nullable: true,
                collation: "utf8mb4_bin")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "source_event_type",
                table: "notification",
                type: "varchar(80)",
                maxLength: 80,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "idx_outbox_lease",
                table: "notification_outbox",
                columns: new[] { "delivery_status", "claimed_until" });

            migrationBuilder.CreateIndex(
                name: "IX_notification_outbox_notification_id",
                table: "notification_outbox",
                column: "notification_id");

            migrationBuilder.CreateIndex(
                name: "uq_notification_source_event",
                table: "notification",
                column: "source_event_key",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_outbox_notification",
                table: "notification_outbox",
                column: "notification_id",
                principalTable: "notification",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            // Legacy rows have no reliable notification identity or display snapshot.
            // Preserve them (and existing inbox items/errors) for explicit operational review.
            // Never infer a relationship from titles, timestamps or application IDs.
            migrationBuilder.Sql("""
                UPDATE notification_outbox
                SET delivery_status = 'FAILED', next_attempt_at = NULL,
                    last_error = COALESCE(last_error, 'LEGACY_OUTBOX_REQUIRES_REVIEW')
                WHERE payload_version = 0 AND delivery_status <> 'SENT';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Check compatibility with the former case-insensitive event-key index before
            // any destructive DDL. A conflicting key must leave the new schema intact.
            migrationBuilder.Sql("""
                DROP TEMPORARY TABLE IF EXISTS __notification_outbox_downgrade_keys;
                CREATE TEMPORARY TABLE __notification_outbox_downgrade_keys (
                    event_key VARCHAR(160) NOT NULL UNIQUE
                ) CHARACTER SET utf8mb4;
                INSERT INTO __notification_outbox_downgrade_keys (event_key)
                SELECT event_key FROM notification_outbox;
                DROP TEMPORARY TABLE __notification_outbox_downgrade_keys;
                """);
            migrationBuilder.DropForeignKey(
                name: "fk_outbox_notification",
                table: "notification_outbox");

            migrationBuilder.DropIndex(
                name: "idx_outbox_lease",
                table: "notification_outbox");

            migrationBuilder.DropIndex(
                name: "IX_notification_outbox_notification_id",
                table: "notification_outbox");

            migrationBuilder.DropIndex(
                name: "uq_notification_source_event",
                table: "notification");

            migrationBuilder.DropColumn(
                name: "claim_token",
                table: "notification_outbox");

            migrationBuilder.DropColumn(
                name: "claimed_until",
                table: "notification_outbox");

            migrationBuilder.DropColumn(
                name: "content",
                table: "notification_outbox");

            migrationBuilder.DropColumn(
                name: "notification_id",
                table: "notification_outbox");

            migrationBuilder.DropColumn(
                name: "notification_type",
                table: "notification_outbox");

            migrationBuilder.DropColumn(
                name: "payload_version",
                table: "notification_outbox");

            migrationBuilder.DropColumn(
                name: "title",
                table: "notification_outbox");

            migrationBuilder.DropColumn(
                name: "source_application_id",
                table: "notification");

            migrationBuilder.DropColumn(
                name: "source_event_key",
                table: "notification");

            migrationBuilder.DropColumn(
                name: "source_event_type",
                table: "notification");

            migrationBuilder.AlterColumn<string>(
                name: "event_key",
                table: "notification_outbox",
                type: "varchar(160)",
                maxLength: 160,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(160)",
                oldMaxLength: 160,
                oldCollation: "utf8mb4_bin")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }
    }
}
