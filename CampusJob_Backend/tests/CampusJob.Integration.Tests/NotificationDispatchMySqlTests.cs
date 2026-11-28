using System.Collections.Concurrent;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Application.Features.Notifications.Commands.ClaimNotificationOutbox;
using CampusJob.Application.Features.Notifications.Commands.CompleteNotificationOutbox;
using CampusJob.Application.Features.Notifications.DTOs;
using CampusJob.Application.Features.Notifications.Queries.GetNotificationDispatchCandidates;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CampusJob.Integration.Tests;

public sealed class NotificationDispatchMySqlTests(ApplicationMySqlTestDatabase database) : IClassFixture<ApplicationMySqlTestDatabase>, IAsyncLifetime
{
    private readonly Clock _clock = new();
    public async Task InitializeAsync()
    {
        // This fixture owns a generated disposable database; tests in this class run sequentially.
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ApplicationMySqlTestDatabase.ConnectionVariable))) return;
        await using var context = database.Context();
        await context.NotificationOutboxes.ExecuteDeleteAsync();
        await context.Notifications.ExecuteDeleteAsync();
    }
    public Task DisposeAsync() => Task.CompletedTask;
    private ClaimNotificationOutboxHandler Claim(CampusJobDbContext context) => new(new NotificationOutboxRepository(context),
        new EfUnitOfWork(context), _clock, NullLogger<ClaimNotificationOutboxHandler>.Instance);
    private CompleteNotificationOutboxHandler Complete(CampusJobDbContext context) => new(new NotificationOutboxRepository(context),
        new EfUnitOfWork(context), _clock, NullLogger<CompleteNotificationOutboxHandler>.Instance);

    [ApplicationMySqlFact]
    public async Task TwoConcurrentClaimsProduceExactlyOneOwnerAndOneAttempt()
    {
        var data = await SeedAsync();
        async Task<NotificationOutboxClaimDto?> TryClaim()
        {
            await using var context = database.Context();
            return (await Claim(context).HandleAsync(new(data.Id))).Value;
        }
        var claims = await Task.WhenAll(TryClaim(), TryClaim());
        var winner = Assert.Single(claims, c => c is not null)!;
        var stored = await ReadAsync(data.Id);
        Assert.Equal(winner.ClaimToken, stored.ClaimToken);
        Assert.Equal(1, stored.AttemptCount);
        Assert.Equal(NotificationOutboxDeliveryStatus.Processing, stored.DeliveryStatus);
    }

    [ApplicationMySqlFact]
    public async Task SkipLockedDoesNotWaitForAnotherTransaction()
    {
        var data = await SeedAsync();
        await using var owner = database.Context();
        var uow = new EfUnitOfWork(owner);
        await uow.BeginReadCommittedTransactionAsync();
        Assert.NotNull(await new NotificationOutboxRepository(owner).GetForUpdateAsync(data.Id, false));
        await using var competitor = database.Context();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try { Assert.Null((await Claim(competitor).HandleAsync(new(data.Id), timeout.Token)).Value); }
        finally { await uow.RollbackTransactionAsync(CancellationToken.None); }
        await using var fresh = database.Context();
        Assert.NotNull((await Claim(fresh).HandleAsync(new(data.Id))).Value);
    }

    [ApplicationMySqlFact]
    public async Task ScanDoesNotObserveAnUncommittedBusinessEvent()
    {
        var source = await database.SeedAsync();
        await using var writer = database.Context();
        var uow = new EfUnitOfWork(writer);
        await uow.BeginReadCommittedTransactionAsync();
        var notice = new Notification { UserId = source.Owner, NotificationType = "SYSTEM", Title = "Uncommitted", Content = "Uncommitted event" };
        var row = new NotificationOutbox { EventKey = "UNCOMMITTED:" + Guid.NewGuid().ToString("N"), EventType = "TEST", RecipientUserId = source.Owner, Payload = "{}" };
        await new NotificationOutboxRepository(writer).AddAsync(notice, row);
        await uow.SaveChangesAsync();
        await using var observer = database.Context();
        Assert.DoesNotContain(row.Id, await new NotificationOutboxRepository(observer).GetDispatchCandidateIdsAsync(_clock.UtcNow, 50));
        await uow.CommitTransactionAsync();
        Assert.Contains(row.Id, await new NotificationOutboxRepository(observer).GetDispatchCandidateIdsAsync(_clock.UtcNow, 50));
    }

    [ApplicationMySqlFact]
    public async Task RecoveryFencesOldWorkerAndPreservesBusinessState()
    {
        var data = await SeedAsync();
        NotificationOutboxClaimDto first;
        await using (var context = database.Context()) first = (await Claim(context).HandleAsync(new(data.Id, 10))).Value!;
        _clock.UtcNow = first.ClaimedUntilUtc;
        await using (var context = database.Context()) Assert.False((await Complete(context).HandleAsync(new(data.Id, first.ClaimToken, NotificationDispatchOutcome.Delivered))).Value);
        await using (var context = database.Context()) Assert.Null((await Claim(context).HandleAsync(new(data.Id))).Value);
        var expired = await ReadAsync(data.Id);
        Assert.Equal("DISPATCH_LEASE_EXPIRED", expired.LastError);
        _clock.UtcNow = expired.NextAttemptAtUtc!.Value;
        NotificationOutboxClaimDto second;
        await using (var context = database.Context()) second = (await Claim(context).HandleAsync(new(data.Id))).Value!;
        Assert.NotEqual(first.ClaimToken, second.ClaimToken);
        await using (var context = database.Context()) Assert.False((await Complete(context).HandleAsync(new(data.Id, first.ClaimToken, NotificationDispatchOutcome.TransientFailure))).Value);
        await using (var context = database.Context()) Assert.True((await Complete(context).HandleAsync(new(data.Id, second.ClaimToken, NotificationDispatchOutcome.Delivered))).Value);
        Assert.Equal(NotificationOutboxDeliveryStatus.Sent, (await ReadAsync(data.Id)).DeliveryStatus);
        await AssertBusinessUnchangedAsync(data);
    }

    [ApplicationMySqlFact]
    public async Task WorkerRetriesAtOneFiveFifteenMinutesAndStopsAfterFourAttempts()
    {
        var data = await SeedAsync();
        var sender = new Sender { Send = (_, _, _) => Task.FromException(new InvalidOperationException("sensitive-provider-secret")) };
        await using var provider = Provider(sender);
        using var worker = Worker(provider);
        var minutes = new[] { 1, 5, 15 };
        for (var attempt = 1; attempt <= 4; attempt++)
        {
            Assert.Equal(0, await worker.RunOnceAsync());
            var row = await ReadAsync(data.Id);
            Assert.Equal(attempt, row.AttemptCount);
            Assert.Equal("REALTIME_DELIVERY_FAILED", row.LastError);
            Assert.Null(row.ClaimToken);
            if (attempt < 4)
            {
                Assert.Equal(_clock.UtcNow.AddMinutes(minutes[attempt - 1]), row.NextAttemptAtUtc);
                Assert.Equal(0, await worker.RunOnceAsync());
                _clock.UtcNow = row.NextAttemptAtUtc!.Value;
            }
            else Assert.Null(row.NextAttemptAtUtc);
        }
        Assert.Equal(0, await worker.RunOnceAsync());
        Assert.Equal(4, sender.Attempts.Count);
        await AssertBusinessUnchangedAsync(data);
    }

    [ApplicationMySqlFact]
    public async Task SlowSenderHoldsNoDatabaseLockAndAnotherWorkerCannotDoubleSend()
    {
        var data = await SeedAsync();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sender = new Sender { Send = (_, _, _) => { started.TrySetResult(); return release.Task; } };
        await using var provider = Provider(sender);
        using var first = Worker(provider);
        using var second = Worker(provider);
        var run = first.RunOnceAsync();
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await using var observer = database.Context();
            var uow = new EfUnitOfWork(observer);
            await uow.BeginReadCommittedTransactionAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            Assert.NotNull(await new NotificationOutboxRepository(observer).GetForUpdateAsync(data.Id, false, timeout.Token));
            await uow.RollbackTransactionAsync();
            Assert.Equal(0, await second.RunOnceAsync());
        }
        finally { release.TrySetResult(); }
        Assert.Equal(1, await run);
        Assert.Single(sender.Attempts);
        await AssertBusinessUnchangedAsync(data);
    }

    [ApplicationMySqlFact]
    public async Task DelayedOldSenderCannotOverwriteARecoveredSuccessfulAttempt()
    {
        var data = await SeedAsync();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sender = new Sender();
        sender.Send = (_, _, _) => { if (sender.Attempts.Count != 1) return Task.CompletedTask; started.TrySetResult(); return release.Task; };
        await using var provider = Provider(sender);
        using var first = Worker(provider);
        using var recovered = Worker(provider);
        var late = first.RunOnceAsync();
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            _clock.UtcNow = (await ReadAsync(data.Id)).ClaimedUntilUtc!.Value;
            Assert.Equal(0, await recovered.RunOnceAsync());
            _clock.UtcNow = (await ReadAsync(data.Id)).NextAttemptAtUtc!.Value;
            Assert.Equal(1, await recovered.RunOnceAsync());
        }
        finally { release.TrySetResult(); }
        Assert.Equal(0, await late);
        Assert.Equal(2, sender.Attempts.Count);
        Assert.Single(sender.Attempts.Select(a => a.EventId).Distinct());
        var row = await ReadAsync(data.Id);
        Assert.Equal(NotificationOutboxDeliveryStatus.Sent, row.DeliveryStatus);
        Assert.Equal(2, row.AttemptCount);
        Assert.Null(row.LastError);
        await AssertBusinessUnchangedAsync(data);
    }

    [ApplicationMySqlTheory]
    [InlineData("payload")]
    [InlineData("receipt")]
    [InlineData("blocked")]
    [InlineData("legacy")]
    public async Task InvalidEventsCannotReachTheTransport(string problem)
    {
        var data = await SeedAsync();
        await using (var context = database.Context())
        {
            var row = await context.NotificationOutboxes.FindAsync(data.Id);
            if (problem == "payload") row!.Payload = "[]";
            if (problem == "receipt") row!.NotificationId = null;
            if (problem == "legacy") row!.PayloadVersion = 0;
            if (problem == "blocked") (await context.Users.FindAsync(data.Owner))!.AccountStatus = AccountStatus.Blocked;
            await new EfUnitOfWork(context).SaveChangesAsync();
        }
        var sender = new Sender();
        await using var provider = Provider(sender);
        using var worker = Worker(provider);
        Assert.Equal(0, await worker.RunOnceAsync());
        Assert.Empty(sender.Attempts);
        var stored = await ReadAsync(data.Id);
        Assert.Equal(problem == "legacy" ? NotificationOutboxDeliveryStatus.Pending : NotificationOutboxDeliveryStatus.Failed, stored.DeliveryStatus);
        Assert.Null(stored.NextAttemptAtUtc);
    }

    [ApplicationMySqlFact]
    public async Task CandidateQueryHonorsStateRetryBoundaryLeaseAndPagination()
    {
        var ids = new List<long>();
        for (var i = 0; i < 8; i++) ids.Add((await SeedAsync()).Id);
        await using var context = database.Context();
        var rows = await context.NotificationOutboxes.OrderBy(r => r.Id).ToArrayAsync();
        rows[1].DeliveryStatus = NotificationOutboxDeliveryStatus.Failed; rows[1].NextAttemptAtUtc = _clock.UtcNow;
        rows[2].DeliveryStatus = NotificationOutboxDeliveryStatus.Failed; rows[2].NextAttemptAtUtc = _clock.UtcNow.AddSeconds(1);
        rows[3].DeliveryStatus = NotificationOutboxDeliveryStatus.Failed;
        rows[4].DeliveryStatus = NotificationOutboxDeliveryStatus.Sent;
        rows[5].DeliveryStatus = NotificationOutboxDeliveryStatus.Processing; rows[5].ClaimToken = "active"; rows[5].ClaimedUntilUtc = _clock.UtcNow.AddSeconds(1);
        rows[6].DeliveryStatus = NotificationOutboxDeliveryStatus.Processing; rows[6].ClaimToken = "expired"; rows[6].ClaimedUntilUtc = _clock.UtcNow;
        rows[7].PayloadVersion = 0;
        await new EfUnitOfWork(context).SaveChangesAsync();
        var repository = new NotificationOutboxRepository(context);
        Assert.Equal(new[] { ids[0], ids[1], ids[6] }, await repository.GetDispatchCandidateIdsAsync(_clock.UtcNow, 50));
        Assert.Equal(new[] { ids[1] }, await repository.GetDispatchCandidateIdsAsync(_clock.UtcNow, 1, ids[0]));
    }

    private async Task<Scenario> SeedAsync()
    {
        var source = await database.SeedAsync();
        await using var context = database.Context();
        var application = new CampusJob.Domain.Entities.Application { JobId = source.JobId, JobTimeSlotId = source.FirstShift, JobSeekerId = source.Owner };
        context.Applications.Add(application);
        await new EfUnitOfWork(context).SaveChangesAsync();
        var notice = new Notification { UserId = source.Owner, NotificationType = "SYSTEM", Title = "Test event", Content = "Persisted notification", CreatedAtUtc = _clock.UtcNow };
        var row = new NotificationOutbox { EventKey = "DISPATCH:" + Guid.NewGuid().ToString("N"), EventType = "TEST_EVENT", ApplicationId = application.Id,
            RecipientUserId = source.Owner, Payload = "{\"applicationId\":" + application.Id + "}", CreatedAtUtc = _clock.UtcNow };
        await new NotificationOutboxRepository(context).AddAsync(notice, row);
        await new EfUnitOfWork(context).SaveChangesAsync();
        return new(row.Id, application.Id, source.Owner, source.FirstShift);
    }
    private async Task<NotificationOutbox> ReadAsync(long id)
    {
        await using var context = database.Context();
        return await context.NotificationOutboxes.AsNoTracking().SingleAsync(r => r.Id == id);
    }
    private async Task AssertBusinessUnchangedAsync(Scenario data)
    {
        await using var context = database.Context();
        Assert.Equal(ApplicationStatus.Pending, (await context.Applications.FindAsync(data.ApplicationId))!.Status);
        Assert.False(await context.ApplicationStatusHistories.AnyAsync(h => h.ApplicationId == data.ApplicationId));
        Assert.Equal(1, (await context.JobTimeSlots.FindAsync(data.ShiftId))!.Vacancies);
        Assert.Equal(1, await context.Notifications.CountAsync(n => n.UserId == data.Owner));
        Assert.False((await context.Notifications.SingleAsync(n => n.UserId == data.Owner)).IsRead);
    }
    private ServiceProvider Provider(Sender sender)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => database.Context());
        services.AddScoped<INotificationOutboxRepository, NotificationOutboxRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<ClaimNotificationOutboxHandler>();
        services.AddScoped<CompleteNotificationOutboxHandler>();
        services.AddScoped<RecordNotificationChannelDeliveryHandler>();
        services.AddScoped<GetNotificationDispatchCandidatesHandler>();
        services.AddSingleton<IClock>(_clock);
        services.AddSingleton<IRealtimeNotifier>(sender);
        return services.BuildServiceProvider();
    }
    private static NotificationOutboxWorker Worker(ServiceProvider provider) => new(provider.GetRequiredService<IServiceScopeFactory>(),
        NullLogger<NotificationOutboxWorker>.Instance, Options.Create(new NotificationOutboxOptions
        {
            EnableRealtimeDelivery = true,
            EnableEmailDelivery = false,
            EnablePushDelivery = false
        }));
    private sealed record Scenario(long Id, long ApplicationId, string Owner, long ShiftId);
    private sealed class Clock : IClock { public DateTime UtcNow { get; set; } = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc); }
    private sealed class Sender : IRealtimeNotifier
    {
        public readonly ConcurrentQueue<RealtimeNotificationEvent> Attempts = new();
        public Func<string, RealtimeNotificationEvent, CancellationToken, Task>? Send;
        public async Task SendNotificationToUserAsync(string userId, RealtimeNotificationEvent notification, CancellationToken cancellationToken = default)
        { Attempts.Enqueue(notification); if (Send is not null) await Send(userId, notification, cancellationToken); }
    }
}

public sealed class ApplicationMySqlTheoryAttribute : Xunit.TheoryAttribute
{
    public ApplicationMySqlTheoryAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ApplicationMySqlTestDatabase.ConnectionVariable)))
            Skip = "Set CAMPUSJOB_APPLICATION_TEST_MYSQL to run disposable MySQL dispatch tests.";
    }
}
