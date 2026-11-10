using CampusJob.Application.Features.Notifications;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MySqlConnector;

namespace CampusJob.Integration.Tests;

// A separate generated database keeps downgrade/upgrade coverage away from other test fixtures.
public sealed class NotificationOutboxMigrationMySqlTests(ApplicationMySqlTestDatabase database) : IClassFixture<ApplicationMySqlTestDatabase>
{
    [ApplicationMySqlFact]
    public async Task UpgradePreservesInboxAndQuarantinesUnlinkedLegacyRowsWithoutGuessing()
    {
        await using var context = database.Context();
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync("20261107084907_AddJobSalaryType");
        var data = await database.SeedAsync();
        var now = DateTime.UtcNow;
        // Indistinguishable inbox rows must never be matched heuristically to an old event.
        for (var i = 0; i < 2; i++)
            await context.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO notification (user_id, notification_type, title, content, is_read, created_at) VALUES ({data.Owner}, 'SYSTEM', 'Same title', 'Same content', 0, {now})");
        foreach (var status in new[] { "PENDING", "PROCESSING", "FAILED", "SENT" })
        {
            var key = "LEGACY:" + status;
            string? oldError = status == "FAILED" ? "Original provider error" : null;
            await context.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO notification_outbox (event_key, event_type, recipient_user_id, payload, delivery_status, attempt_count, next_attempt_at, delivered_at, last_error, created_at) VALUES ({key}, 'LEGACY_TEST', {data.Owner}, '{{}}', {status}, 2, {now}, {now}, {oldError}, {now})");
        }
        await migrator.MigrateAsync();
        var inbox = await context.Notifications.AsNoTracking().ToListAsync();
        Assert.Equal(2, inbox.Count);
        Assert.All(inbox, n => { Assert.Null(n.SourceEventKey); Assert.Equal("Same content", n.Content); });
        var rows = await context.NotificationOutboxes.AsNoTracking().ToListAsync();
        Assert.Equal(4, rows.Count);
        Assert.All(rows, row => { Assert.Null(row.NotificationId); Assert.Equal(0, row.PayloadVersion); Assert.Equal(2, row.AttemptCount); Assert.Equal("{}", row.Payload); });
        Assert.Equal(NotificationOutboxDeliveryStatus.Sent, rows.Single(r => r.EventKey == "LEGACY:SENT").DeliveryStatus);
        foreach (var row in rows.Where(r => r.EventKey != "LEGACY:SENT"))
        {
            Assert.Equal(NotificationOutboxDeliveryStatus.Failed, row.DeliveryStatus);
            Assert.Null(row.NextAttemptAtUtc);
            Assert.Equal(row.EventKey == "LEGACY:FAILED" ? "Original provider error" : NotificationOutboxEvent.LegacyReviewRequired, row.LastError);
        }
        Assert.False(context.Database.HasPendingModelChanges());

        // A downgrade must reject newly valid case-distinct keys before dropping any columns.
        foreach (var key in new[] { "case-distinct-key", "CASE-DISTINCT-KEY" })
            await context.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO notification_outbox (event_key, event_type, recipient_user_id, payload, delivery_status, created_at) VALUES ({key}, 'TEST', {data.Owner}, '{{}}', 'SENT', {now})");
        await Assert.ThrowsAsync<MySqlException>(() => migrator.MigrateAsync("20261107084907_AddJobSalaryType"));
        Assert.Contains("20261110070228_LinkNotificationOutboxEvents", await context.Database.GetAppliedMigrationsAsync());
        Assert.Equal(6, await context.NotificationOutboxes.AsNoTracking().CountAsync());
        Assert.Equal(2, await context.Notifications.AsNoTracking().CountAsync());
    }
}
