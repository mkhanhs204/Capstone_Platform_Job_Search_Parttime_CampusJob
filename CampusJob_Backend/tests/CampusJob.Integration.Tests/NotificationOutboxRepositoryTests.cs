using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Notifications;
using CampusJob.Domain.Entities;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using System.Text.RegularExpressions;

namespace CampusJob.Integration.Tests;

public sealed class NotificationOutboxRepositoryTests
{
    private readonly string _database = "notification-outbox-" + Guid.NewGuid().ToString("N");
    private CampusJobDbContext Context() => new(new DbContextOptionsBuilder<CampusJobDbContext>().UseInMemoryDatabase(_database).Options);
    private static (Notification Notice, NotificationOutbox Outbox) Event(string key = "EVENT:12:owner", string owner = "owner", string type = "APPLICATION_OFFERED", long? applicationId = 12) =>
        (new() { UserId = owner, NotificationType = "OFFER", Title = "Original", Content = "Original content" },
         new() { EventKey = key, EventType = type, RecipientUserId = owner, ApplicationId = applicationId, Payload = "{\"applicationId\":12}" });

    [Fact]
    public async Task StageDoesNotSaveAndUnitOfWorkPersistsBothRecordsWithLink()
    {
        await using var writer = Context();
        var (notice, outbox) = Event();
        Assert.True(await new NotificationOutboxRepository(writer).AddAsync(notice, outbox));
        await using (var observer = Context())
        {
            Assert.Empty(await observer.Notifications.ToListAsync());
            Assert.Empty(await observer.NotificationOutboxes.ToListAsync());
        }
        await new EfUnitOfWork(writer).SaveChangesAsync();
        await using var reader = Context();
        var stored = await reader.NotificationOutboxes.Include(x => x.Notification).SingleAsync();
        Assert.Equal((await reader.Notifications.SingleAsync()).Id, stored.NotificationId);
        Assert.Equal(stored.EventKey, stored.Notification!.SourceEventKey);
        Assert.Equal(stored.NotificationId, NotificationOutboxEvent.ToRealtimeEvent(stored).Id);
    }

    [Fact]
    public async Task DuplicateBeforeSaveAndAfterSaveDoesNotStageAnotherNotification()
    {
        await using var writer = Context();
        var repository = new NotificationOutboxRepository(writer);
        var first = Event(); var second = Event();
        Assert.True(await repository.AddAsync(first.Notice, first.Outbox));
        Assert.False(await repository.AddAsync(first.Notice, first.Outbox));
        first.Notice.Content = "Edited inbox content";
        Assert.False(await repository.AddAsync(first.Notice, first.Outbox));
        Assert.Equal("Original content", first.Outbox.Content);
        first.Notice.Content = "Original content";
        Assert.False(await repository.AddAsync(second.Notice, second.Outbox));
        Assert.Single(writer.ChangeTracker.Entries<Notification>());
        await new EfUnitOfWork(writer).SaveChangesAsync();
        await using var retry = Context();
        var repeated = Event(); repeated.Notice.Content = "Must not overwrite original";
        Assert.False(await new NotificationOutboxRepository(retry).AddAsync(repeated.Notice, repeated.Outbox));
        Assert.Empty(retry.ChangeTracker.Entries<Notification>());
        Assert.Equal("Original content", (await retry.Notifications.SingleAsync()).Content);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeliveredOutboxRetentionDoesNotAllowNotificationRecreation(bool changedType)
    {
        await using (var writer = Context())
        {
            var first = Event();
            await new NotificationOutboxRepository(writer).AddAsync(first.Notice, first.Outbox);
            await new EfUnitOfWork(writer).SaveChangesAsync();
            writer.NotificationOutboxes.Remove(first.Outbox);
            await new EfUnitOfWork(writer).SaveChangesAsync();
        }
        await using var retry = Context();
        var repeated = Event(type: changedType ? "OTHER" : "APPLICATION_OFFERED");
        if (changedType)
            Assert.Same(ErrorCode.NotificationEventConflict,
                (await Assert.ThrowsAsync<AppException>(() => new NotificationOutboxRepository(retry).AddAsync(repeated.Notice, repeated.Outbox))).ErrorCode);
        else
            Assert.False(await new NotificationOutboxRepository(retry).AddAsync(repeated.Notice, repeated.Outbox));
        await new EfUnitOfWork(retry).SaveChangesAsync();
        Assert.Single(await retry.Notifications.ToListAsync());
        Assert.Empty(await retry.NotificationOutboxes.ToListAsync());
    }

    [Theory]
    [InlineData("another-owner", "APPLICATION_OFFERED", 12)]
    [InlineData("owner", "OTHER_TYPE", 12)]
    [InlineData("owner", "APPLICATION_OFFERED", 13)]
    public async Task EventKeyReuseWithDifferentIdentityIsRejected(string owner, string type, long applicationId)
    {
        await using var context = Context();
        var repository = new NotificationOutboxRepository(context);
        var first = Event(); await repository.AddAsync(first.Notice, first.Outbox);
        var reused = Event(owner: owner, type: type, applicationId: applicationId);
        Assert.Same(ErrorCode.NotificationEventConflict,
            (await Assert.ThrowsAsync<AppException>(() => repository.AddAsync(reused.Notice, reused.Outbox))).ErrorCode);
        Assert.Single(context.ChangeTracker.Entries<Notification>());
    }

    [Fact]
    public async Task CancellationAndValidationDoNotStagePartialGraphs()
    {
        await using var context = Context();
        var repository = new NotificationOutboxRepository(context);
        var invalid = Event(); invalid.Outbox.Payload = "[]";
        await Assert.ThrowsAsync<AppException>(() => repository.AddAsync(invalid.Notice, invalid.Outbox));
        var valid = Event();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => repository.AddAsync(valid.Notice, valid.Outbox, new CancellationToken(true)));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public void RelationalModelHasUniqueEventIdentityLinkAndLeaseConcurrencyToken()
    {
        using var context = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=127.0.0.1;Database=unused;Uid=unused", new MySqlServerVersion(new Version(8, 0, 21)), o => o.UseNetTopologySuite()).Options);
        var notice = context.Model.FindEntityType(typeof(Notification))!;
        var outbox = context.Model.FindEntityType(typeof(NotificationOutbox))!;
        Assert.Contains(notice.GetIndexes(), i => i.IsUnique && i.Properties.Single().Name == nameof(Notification.SourceEventKey));
        Assert.Contains(outbox.GetForeignKeys(), f => f.PrincipalEntityType == notice && f.Properties.Single().Name == nameof(NotificationOutbox.NotificationId));
        Assert.True(outbox.FindProperty(nameof(NotificationOutbox.ClaimToken))!.IsConcurrencyToken);
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Theory]
    [InlineData("notification")]
    [InlineData("notification_outbox")]
    public void NotificationTablesMatchCheckedInDdl(string table)
    {
        using var context = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=127.0.0.1;Database=unused;Uid=unused", new MySqlServerVersion(new Version(8, 0, 21)), o => o.UseNetTopologySuite()).Options);
        var sql = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "schema.sql"));
        var body = Regex.Match(sql, $@"CREATE TABLE {table} \(([\s\S]*?)\) ENGINE=InnoDB;").Groups[1].Value;
        var columns = Regex.Matches(body, @"^\s*(\w+)\s+(?:BIGINT|INT|VARCHAR\(\d+\)|TEXT|BOOLEAN|DATETIME|JSON|ENUM\([^)]*\))([^\r\n]*)", RegexOptions.Multiline);
        var entity = context.Model.GetEntityTypes().Single(e => e.GetTableName() == table);
        var store = StoreObjectIdentifier.Table(table, null);
        Assert.Equal(columns.Count, entity.GetProperties().Count());
        foreach (Match column in columns)
        {
            var property = entity.GetProperties().Single(p => p.GetColumnName(store) == column.Groups[1].Value);
            var nullable = !column.Groups[2].Value.Contains("NOT NULL") && !column.Groups[2].Value.Contains("PRIMARY KEY");
            Assert.Equal(nullable, property.IsNullable);
        }
    }
}
