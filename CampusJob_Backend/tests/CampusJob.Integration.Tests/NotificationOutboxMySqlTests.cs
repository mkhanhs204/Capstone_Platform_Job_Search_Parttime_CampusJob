using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Notifications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Integration.Tests;

public sealed class NotificationOutboxMySqlTests(ApplicationMySqlTestDatabase database) : IClassFixture<ApplicationMySqlTestDatabase>
{
    private static (Notification Notice, NotificationOutbox Outbox) Event(string owner, string key, long? applicationId = null) =>
        (new() { UserId = owner, NotificationType = "SYSTEM", Title = "Test event", Content = "Durable test event" },
         new() { EventKey = key, EventType = "TEST_EVENT", RecipientUserId = owner, ApplicationId = applicationId, Payload = "{\"source\":\"test\"}" });

    [ApplicationMySqlFact]
    public async Task UnitOfWorkCommitsLinkAndSnapshotAndReplaySurvivesRetention()
    {
        var data = await database.SeedAsync();
        var key = "TEST:" + Guid.NewGuid().ToString("N");
        await using (var writer = database.Context())
        {
            var item = Event(data.Owner, key);
            Assert.True(await new NotificationOutboxRepository(writer).AddAsync(item.Notice, item.Outbox));
            await new EfUnitOfWork(writer).SaveChangesAsync();
            Assert.Equal(item.Notice.Id, item.Outbox.NotificationId);
        }
        await using (var reader = database.Context())
        {
            var stored = await reader.NotificationOutboxes.Include(o => o.Notification).SingleAsync(o => o.EventKey == key);
            Assert.Equal(stored.Notification!.Id, NotificationOutboxEvent.ToRealtimeEvent(stored).Id);
            Assert.Equal(key, stored.Notification.SourceEventKey);
            Assert.Equal("TEST_EVENT", stored.Notification.SourceEventType);
            Assert.Equal(1, stored.PayloadVersion);
            // Simulate only the delivered-outbox retention path, retaining the inbox item.
            stored.DeliveryStatus = NotificationOutboxDeliveryStatus.Sent;
            stored.DeliveredAtUtc = DateTime.UtcNow.AddDays(-30);
            await new EfUnitOfWork(reader).SaveChangesAsync();
            reader.NotificationOutboxes.Remove(stored);
            await new EfUnitOfWork(reader).SaveChangesAsync();
        }
        await using var retry = database.Context();
        var repeated = Event(data.Owner, key);
        Assert.False(await new NotificationOutboxRepository(retry).AddAsync(repeated.Notice, repeated.Outbox));
        await new EfUnitOfWork(retry).SaveChangesAsync();
        Assert.Equal(1, await retry.Notifications.CountAsync(n => n.SourceEventKey == key));
        Assert.False(await retry.NotificationOutboxes.AnyAsync(o => o.EventKey == key));
    }

    [ApplicationMySqlFact]
    public async Task BusinessMutationAndBothNotificationRecordsRollBackTogether()
    {
        var data = await database.SeedAsync();
        var key = "ROLLBACK:" + Guid.NewGuid().ToString("N");
        await using var writer = database.Context();
        var original = (await writer.Jobs.FindAsync(data.JobId))!.Title;
        var uow = new EfUnitOfWork(writer);
        await uow.BeginTransactionAsync();
        (await writer.Jobs.FindAsync(data.JobId))!.Title = "Must roll back";
        var item = Event(data.Owner, key);
        await new NotificationOutboxRepository(writer).AddAsync(item.Notice, item.Outbox);
        await uow.SaveChangesAsync();
        await uow.RollbackTransactionAsync();
        await using var check = database.Context();
        Assert.Equal(original, (await check.Jobs.FindAsync(data.JobId))!.Title);
        Assert.False(await check.NotificationOutboxes.AnyAsync(o => o.EventKey == key));
        Assert.False(await check.Notifications.AnyAsync(n => n.SourceEventKey == key));
    }

    [ApplicationMySqlFact]
    public async Task ConcurrentSameEventHasOneWinnerAndLosingBusinessMutationRollsBack()
    {
        var data = await database.SeedAsync();
        var key = "CONCURRENT:" + Guid.NewGuid().ToString("N");
        await using var first = database.Context();
        await using var second = database.Context();
        var firstUow = new EfUnitOfWork(first);
        var secondUow = new EfUnitOfWork(second);
        await firstUow.BeginReadCommittedTransactionAsync();
        await secondUow.BeginReadCommittedTransactionAsync();
        var firstItem = Event(data.Owner, key);
        var secondItem = Event(data.Owner, key);
        Assert.True(await new NotificationOutboxRepository(first).AddAsync(firstItem.Notice, firstItem.Outbox));
        Assert.True(await new NotificationOutboxRepository(second).AddAsync(secondItem.Notice, secondItem.Outbox));
        var categoryId = (await second.Jobs.AsNoTracking().SingleAsync(j => j.Id == data.JobId)).CategoryId;
        var category = await second.Categories.SingleAsync(c => c.Id == categoryId);
        var originalName = category.Name;
        category.Name = "Losing mutation";
        await firstUow.SaveChangesAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var competingSave = secondUow.SaveChangesAsync(timeout.Token);
        try { await database.WaitForRowLockAsync(second, timeout.Token, "notification"); }
        finally { await firstUow.CommitTransactionAsync(CancellationToken.None); }
        try
        {
            var error = await Assert.ThrowsAsync<AppException>(() => competingSave);
            Assert.Same(ErrorCode.NotificationEventConflict, error.ErrorCode);
        }
        finally { await secondUow.RollbackTransactionAsync(CancellationToken.None); }
        await using var check = database.Context();
        Assert.Equal(1, await check.Notifications.CountAsync(n => n.SourceEventKey == key));
        Assert.Equal(1, await check.NotificationOutboxes.CountAsync(o => o.EventKey == key));
        Assert.Equal(originalName, (await check.Categories.FindAsync(categoryId))!.Name);
        var repeated = Event(data.Owner, key);
        Assert.False(await new NotificationOutboxRepository(check).AddAsync(repeated.Notice, repeated.Outbox));
    }

    [ApplicationMySqlFact]
    public async Task DatabaseUniqueSourceKeyStillPreventsDuplicateAfterOutboxRemoval()
    {
        var data = await database.SeedAsync();
        var key = "RETAINED:" + Guid.NewGuid().ToString("N");
        await using var context = database.Context();
        var original = Event(data.Owner, key);
        await new NotificationOutboxRepository(context).AddAsync(original.Notice, original.Outbox);
        await new EfUnitOfWork(context).SaveChangesAsync();
        context.NotificationOutboxes.Remove(original.Outbox);
        await new EfUnitOfWork(context).SaveChangesAsync();
        await using var bypass = database.Context();
        // Deliberately bypass the staging guard to exercise the real unique constraint.
        bypass.Notifications.Add(new() { SourceEventKey = key, UserId = data.Owner, NotificationType = "SYSTEM", Title = "Duplicate", Content = "Duplicate" });
        var error = await Assert.ThrowsAsync<AppException>(() => new EfUnitOfWork(bypass).SaveChangesAsync());
        Assert.Same(ErrorCode.NotificationEventConflict, error.ErrorCode);
    }

    [ApplicationMySqlFact]
    public async Task ReminderQueryDoesNotResendAfterDeliveredOutboxRetention()
    {
        var data = await database.SeedAsync();
        long applicationId;
        await using (var seed = database.Context())
        {
            var application = new CampusJob.Domain.Entities.Application
                { JobId = data.JobId, JobTimeSlotId = data.FirstShift, JobSeekerId = data.Owner };
            application.MoveToTestStatus(ApplicationStatus.Completed);
            application.CompletedAtUtc = DateTime.UtcNow.AddDays(-2);
            seed.Applications.Add(application);
            await new EfUnitOfWork(seed).SaveChangesAsync();
            applicationId = application.Id;
            var item = Event(data.Owner, $"REVIEW_REMINDER:{applicationId}", applicationId);
            item.Outbox.EventType = "POST_JOB_REVIEW_REMINDER";
            await new NotificationOutboxRepository(seed).AddAsync(item.Notice, item.Outbox);
            await new EfUnitOfWork(seed).SaveChangesAsync();
            seed.NotificationOutboxes.Remove(item.Outbox);
            await new EfUnitOfWork(seed).SaveChangesAsync();
        }
        await using var check = database.Context();
        var candidates = await new ApplicationRepository(check).GetCompletedApplicationsPendingReviewReminderAsync(DateTime.UtcNow);
        Assert.DoesNotContain(candidates, a => a.Id == applicationId);
    }
}
