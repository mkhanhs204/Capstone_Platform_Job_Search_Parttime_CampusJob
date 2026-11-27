using CampusJob.Application.Features.Notifications;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MySqlConnector;

namespace CampusJob.Integration.Tests;

// A separate empty disposable database exercises forward upgrade from the legacy migration without downgrading unrelated later FKs.
public sealed class NotificationOutboxMigrationMySqlTests
{
    [ApplicationMySqlFact]
    public async Task UpgradePreservesInboxAndQuarantinesUnlinkedLegacyRowsWithoutGuessing()
    {
        var baseConnection = Environment.GetEnvironmentVariable(ApplicationMySqlTestDatabase.ConnectionVariable);
        Assert.False(string.IsNullOrWhiteSpace(baseConnection));

        var dbName = "campusjob_mig_test_" + Guid.NewGuid().ToString("N");
        var adminConn = new MySqlConnectionStringBuilder(baseConnection) { Database = string.Empty, Pooling = false, DateTimeKind = MySqlDateTimeKind.Utc };
        var dbConn = new MySqlConnectionStringBuilder(adminConn.ConnectionString) { Database = dbName };

        await ExecuteSqlAsync(adminConn.ConnectionString, $"CREATE DATABASE `{dbName}` CHARACTER SET utf8mb4");
        try
        {
            await using var context = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
                .UseMySql(dbConn.ConnectionString, new MySqlServerVersion(new Version(8, 0, 21)), mysql => mysql.UseNetTopologySuite()).Options);
            var migrator = context.GetService<IMigrator>();
            await migrator.MigrateAsync("20261107084907_AddJobSalaryType");

            var ownerId = "legacy_owner_" + Guid.NewGuid().ToString("N");
            var now = DateTime.UtcNow;
            await context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO users (id, username, email, password_hash, full_name, account_status, role_id, created_at, updated_at)
                SELECT {ownerId}, {ownerId}, {ownerId + "@example.test"}, 'hash', 'Legacy Owner', 'ACTIVE', id, {now}, {now}
                FROM roles WHERE name = 'JOBSEEKER' LIMIT 1
                """);

            // Indistinguishable inbox rows must never be matched heuristically to an old event.
            for (var i = 0; i < 2; i++)
                await context.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO notification (user_id, notification_type, title, content, is_read, created_at) VALUES ({ownerId}, 'SYSTEM', 'Same title', 'Same content', 0, {now})");
            foreach (var status in new[] { "PENDING", "PROCESSING", "FAILED", "SENT" })
            {
                var key = "LEGACY:" + status;
                string? oldError = status == "FAILED" ? "Original provider error" : null;
                await context.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO notification_outbox (event_key, event_type, recipient_user_id, payload, delivery_status, attempt_count, next_attempt_at, delivered_at, last_error, created_at) VALUES ({key}, 'LEGACY_TEST', {ownerId}, '{{}}', {status}, 2, {now}, {now}, {oldError}, {now})");
            }

            await migrator.MigrateAsync("20261110070228_LinkNotificationOutboxEvents");

            // A downgrade must reject newly valid case-distinct keys before dropping any columns.
            foreach (var key in new[] { "case-distinct-key", "CASE-DISTINCT-KEY" })
                await context.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO notification_outbox (event_key, event_type, recipient_user_id, payload, delivery_status, created_at) VALUES ({key}, 'TEST', {ownerId}, '{{}}', 'SENT', {now})");
            await Assert.ThrowsAsync<MySqlException>(() => migrator.MigrateAsync("20261107084907_AddJobSalaryType"));
            Assert.Contains("20261110070228_LinkNotificationOutboxEvents", await context.Database.GetAppliedMigrationsAsync());

            // Continue upgrading all the way to the latest model and verify state.
            await migrator.MigrateAsync();
            var inbox = await context.Notifications.AsNoTracking().ToListAsync();
            Assert.Equal(2, inbox.Count);
            Assert.All(inbox, n => { Assert.Null(n.SourceEventKey); Assert.Equal("Same content", n.Content); });
            var rows = await context.NotificationOutboxes.AsNoTracking().ToListAsync();
            Assert.Equal(6, rows.Count);
            var legacyRows = rows.Where(r => r.EventKey.StartsWith("LEGACY:", StringComparison.Ordinal)).ToList();
            Assert.Equal(4, legacyRows.Count);
            Assert.All(legacyRows, row => { Assert.Null(row.NotificationId); Assert.Equal(0, row.PayloadVersion); Assert.Equal(2, row.AttemptCount); Assert.Equal("{}", row.Payload); });
            Assert.Equal(NotificationOutboxDeliveryStatus.Sent, legacyRows.Single(r => r.EventKey == "LEGACY:SENT").DeliveryStatus);
            foreach (var row in legacyRows.Where(r => r.EventKey != "LEGACY:SENT"))
            {
                Assert.Equal(NotificationOutboxDeliveryStatus.Failed, row.DeliveryStatus);
                Assert.Null(row.NextAttemptAtUtc);
                Assert.Equal(row.EventKey == "LEGACY:FAILED" ? "Original provider error" : NotificationOutboxEvent.LegacyReviewRequired, row.LastError);
            }
            Assert.False(context.Database.HasPendingModelChanges());
        }
        finally
        {
            await ExecuteSqlAsync(adminConn.ConnectionString, $"DROP DATABASE IF EXISTS `{dbName}`");
        }
    }

    private static async Task ExecuteSqlAsync(string connectionString, string sql)
    {
        await using var conn = new MySqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new MySqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }
}
