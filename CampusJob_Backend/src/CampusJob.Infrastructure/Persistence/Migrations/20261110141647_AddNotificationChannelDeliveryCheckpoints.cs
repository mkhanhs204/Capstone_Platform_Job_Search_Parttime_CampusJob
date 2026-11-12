using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusJob.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationChannelDeliveryCheckpoints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "email_delivered_at",
                table: "notification_outbox",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "realtime_delivered_at",
                table: "notification_outbox",
                type: "datetime",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "email_delivered_at",
                table: "notification_outbox");

            migrationBuilder.DropColumn(
                name: "realtime_delivered_at",
                table: "notification_outbox");
        }
    }
}
