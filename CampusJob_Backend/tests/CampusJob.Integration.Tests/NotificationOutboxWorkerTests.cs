using System.Collections.Concurrent;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Application.Features.Notifications.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CampusJob.Integration.Tests;

public sealed class NotificationOutboxWorkerTests
{
    [Fact]
    public async Task HostedWorkerDispatchesWithoutAnHttpTriggerAndStopsCleanly()
    {
        await using var h = new Harness();
        var id = (await h.SeedAsync())[0];
        var dispatched = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        h.Sender.Send = (_, _, _) => { dispatched.TrySetResult(); return Task.CompletedTask; };
        await h.Worker.StartAsync(CancellationToken.None);
        try
        {
            await dispatched.Task.WaitAsync(TimeSpan.FromSeconds(5));
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            // Completion may race shutdown; either durable result must remain recoverable.
            await h.Worker.StopAsync(timeout.Token);
            var row = await h.ReadAsync(id);
            Assert.Contains(row.DeliveryStatus, new[] { NotificationOutboxDeliveryStatus.Sent, NotificationOutboxDeliveryStatus.Processing });
            Assert.Equal(1, row.AttemptCount);
            Assert.True(h.Worker.ExecuteTask!.IsCompletedSuccessfully);
        }
        finally { await h.Worker.StopAsync(CancellationToken.None); }
    }

    [Fact]
    public async Task SendsOnlyCommittedInboxEventsAndDoesNotRecreateOrMarkThemRead()
    {
        await using var h = new Harness();
        var id = (await h.SeedAsync())[0];
        Assert.Equal(1, await h.Worker.RunOnceAsync());
        var first = Assert.Single(h.Sender.Attempts);
        var row = await h.ReadAsync(id);
        Assert.Equal("notification:" + row.NotificationId, first.Event.EventId);
        Assert.Equal(NotificationOutboxDeliveryStatus.Sent, row.DeliveryStatus);
        Assert.Equal(1, row.AttemptCount);
        Assert.Equal(h.Clock.UtcNow, row.DeliveredAtUtc);
        Assert.Null(row.ClaimToken);
        Assert.Null(row.NextAttemptAtUtc);
        Assert.Equal(0, await h.Worker.RunOnceAsync());
        await using var scope = h.Provider.CreateAsyncScope();
        var receipt = await scope.ServiceProvider.GetRequiredService<CampusJobDbContext>().Notifications.SingleAsync();
        Assert.False(receipt.IsRead);
        Assert.True(h.Faults.DisposedScopes >= 3);
    }

    [Fact]
    public async Task RetryFailureUsesSafeCodeAndLaterRecipientsStillSend()
    {
        await using var h = new Harness();
        var ids = await h.SeedAsync(2);
        h.Sender.Send = (_, e, _) => e.Payload is System.Text.Json.JsonElement p && p.GetProperty("index").GetInt32() == 0
            ? Task.FromException(new InvalidOperationException("provider-token-must-not-be-stored")) : Task.CompletedTask;
        Assert.Equal(1, await h.Worker.RunOnceAsync());
        var failed = await h.ReadAsync(ids[0]);
        Assert.Equal("REALTIME_DELIVERY_FAILED", failed.LastError);
        Assert.Equal(h.Clock.UtcNow.AddMinutes(1), failed.NextAttemptAtUtc);
        Assert.Equal(NotificationOutboxDeliveryStatus.Sent, (await h.ReadAsync(ids[1])).DeliveryStatus);
        h.Clock.UtcNow = failed.NextAttemptAtUtc!.Value;
        h.Sender.Send = null;
        Assert.Equal(1, await h.Worker.RunOnceAsync());
        Assert.Equal(2, (await h.ReadAsync(ids[0])).AttemptCount);
    }

    [Fact]
    public async Task NonCooperativeProviderIsBoundedByTimeoutAndDoesNotBlockTheBatch()
    {
        await using var h = new Harness(new() { DeliveryTimeoutSeconds = 1 });
        var ids = await h.SeedAsync(2);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        h.Sender.Send = (_, e, _) => ((System.Text.Json.JsonElement)e.Payload!).GetProperty("index").GetInt32() == 0 ? release.Task : Task.CompletedTask;
        try
        {
            Assert.Equal(1, await h.Worker.RunOnceAsync().WaitAsync(TimeSpan.FromSeconds(5)));
            var row = await h.ReadAsync(ids[0]);
            Assert.Equal("DELIVERY_TIMEOUT", row.LastError);
            Assert.Equal(h.Clock.UtcNow.AddMinutes(1), row.NextAttemptAtUtc);
            Assert.Equal(NotificationOutboxDeliveryStatus.Sent, (await h.ReadAsync(ids[1])).DeliveryStatus);
        }
        finally { release.TrySetResult(); }
    }

    [Fact]
    public async Task ShutdownLeavesARecoverableLeaseWithoutAcknowledgingAnUnknownDelivery()
    {
        await using var h = new Harness();
        var id = (await h.SeedAsync())[0];
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        h.Sender.Send = (_, _, token) => { started.TrySetResult(); return Task.Delay(Timeout.Infinite, token); };
        using var shutdown = new CancellationTokenSource();
        var run = h.Worker.RunOnceAsync(shutdown.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        shutdown.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
        var row = await h.ReadAsync(id);
        Assert.Equal(NotificationOutboxDeliveryStatus.Processing, row.DeliveryStatus);
        Assert.Equal(1, row.AttemptCount);
        h.Clock.UtcNow = row.ClaimedUntilUtc!.Value;
        using var restarted = h.NewWorker();
        Assert.Equal(0, await restarted.RunOnceAsync());
        row = await h.ReadAsync(id);
        Assert.Equal("DISPATCH_LEASE_EXPIRED", row.LastError);
        h.Clock.UtcNow = row.NextAttemptAtUtc!.Value;
        h.Sender.Send = null;
        Assert.Equal(1, await restarted.RunOnceAsync());
    }

    [Fact]
    public async Task AcknowledgementFailureRecoversWithSameEventIdentityAndOneInboxItem()
    {
        await using var h = new Harness();
        var id = (await h.SeedAsync())[0];
        h.Faults.FailCompletion = true;
        Assert.Equal(0, await h.Worker.RunOnceAsync());
        var row = await h.ReadAsync(id);
        Assert.Equal(NotificationOutboxDeliveryStatus.Processing, row.DeliveryStatus);
        h.Faults.FailCompletion = false;
        h.Clock.UtcNow = row.ClaimedUntilUtc!.Value;
        Assert.Equal(0, await h.Worker.RunOnceAsync());
        h.Clock.UtcNow = (await h.ReadAsync(id)).NextAttemptAtUtc!.Value;
        Assert.Equal(1, await h.Worker.RunOnceAsync());
        Assert.Equal(2, h.Sender.Attempts.Count);
        Assert.Single(h.Sender.Attempts.Select(a => a.Event.EventId).Distinct());
        await using var scope = h.Provider.CreateAsyncScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<CampusJobDbContext>().Notifications.CountAsync());
    }

    [Fact]
    public async Task ScanFailureAndOneBadClaimDoNotStarveLaterBatches()
    {
        await using var h = new Harness(new() { BatchSize = 2 });
        var ids = await h.SeedAsync(3);
        h.Faults.FailScan = true;
        Assert.Equal(0, await h.Worker.RunOnceAsync());
        h.Faults.FailScan = false;
        h.Faults.FailClaimId = ids[0];
        Assert.Equal(1, await h.Worker.RunOnceAsync());
        Assert.Equal(1, await h.Worker.RunOnceAsync());
        Assert.Equal(NotificationOutboxDeliveryStatus.Pending, (await h.ReadAsync(ids[0])).DeliveryStatus);
        Assert.Equal(NotificationOutboxDeliveryStatus.Sent, (await h.ReadAsync(ids[2])).DeliveryStatus);
        h.Faults.FailClaimId = null;
        Assert.Equal(1, await h.Worker.RunOnceAsync());
    }

    [Fact]
    public async Task OverlappingPassOnSameWorkerIsSkipped()
    {
        await using var h = new Harness();
        await h.SeedAsync();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        h.Sender.Send = (_, _, _) => { started.TrySetResult(); return release.Task; };
        var first = h.Worker.RunOnceAsync();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, await h.Worker.RunOnceAsync());
        release.TrySetResult();
        Assert.Equal(1, await first);
        Assert.Single(h.Sender.Attempts);
    }

    [Fact]
    public async Task DisabledWorkerLeavesQueueUntouched()
    {
        await using var h = new Harness(new() { Enabled = false });
        var id = (await h.SeedAsync())[0];
        Assert.Equal(0, await h.Worker.RunOnceAsync());
        Assert.Empty(h.Sender.Attempts);
        Assert.Equal(NotificationOutboxDeliveryStatus.Pending, (await h.ReadAsync(id)).DeliveryStatus);
    }

    [Theory]
    [InlineData(0, 50, 120, 15, 10)]
    [InlineData(30, 0, 120, 15, 10)]
    [InlineData(30, 501, 120, 15, 10)]
    [InlineData(30, 50, 24, 15, 10)]
    [InlineData(30, 50, 120, 0, 10)]
    [InlineData(30, 50, 120, 15, 0)]
    public async Task InvalidTimingOrBatchConfigurationIsRejected(int interval, int batch, int lease, int send, int completion)
    {
        await using var h = new Harness();
        Assert.Throws<OptionsValidationException>(() => new NotificationOutboxWorker(h.Provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<NotificationOutboxWorker>.Instance, Options.Create(new NotificationOutboxOptions
            { IntervalSeconds = interval, BatchSize = batch, LeaseSeconds = lease, DeliveryTimeoutSeconds = send, CompletionTimeoutSeconds = completion })));
    }

    private sealed class Harness : IAsyncDisposable
    {
        public readonly Clock Clock = new();
        public readonly Sender Sender = new();
        public readonly ServiceProvider Provider;
        public readonly DispatchTestFaults Faults;
        public readonly NotificationOutboxWorker Worker;
        private readonly NotificationOutboxOptions _options;
        public Harness(NotificationOutboxOptions? options = null)
        {
            _options = options ?? new();
            var services = new ServiceCollection();
            services.AddLogging();
            var database = Guid.NewGuid().ToString("N");
            services.AddDbContext<CampusJobDbContext>(o => o.UseInMemoryDatabase(database));
            services.AddSingleton<IClock>(Clock);
            services.AddSingleton<IRealtimeNotifier>(Sender);
            services.AddInMemoryNotificationDispatch();
            Provider = services.BuildServiceProvider();
            Faults = Provider.GetRequiredService<DispatchTestFaults>();
            Worker = NewWorker();
        }
        public NotificationOutboxWorker NewWorker() => new(Provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<NotificationOutboxWorker>.Instance, Options.Create(_options));
        public async Task<long[]> SeedAsync(int count = 1)
        {
            await using var scope = Provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            db.Users.Add(new() { Id = "owner", Username = "owner", AccountStatus = AccountStatus.Active });
            var rows = new List<NotificationOutbox>();
            for (var i = 0; i < count; i++)
            {
                var notice = new Notification { UserId = "owner", NotificationType = "SYSTEM", Title = "Title", Content = "Content", CreatedAtUtc = Clock.UtcNow };
                var row = new NotificationOutbox { EventKey = "TEST:" + i, EventType = "TEST", RecipientUserId = "owner", Payload = "{\"index\":" + i + "}", CreatedAtUtc = Clock.UtcNow };
                await scope.ServiceProvider.GetRequiredService<INotificationOutboxRepository>().AddAsync(notice, row);
                rows.Add(row);
            }
            await db.SaveChangesAsync();
            return rows.Select(r => r.Id).ToArray();
        }
        public async Task<NotificationOutbox> ReadAsync(long id)
        {
            await using var scope = Provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<CampusJobDbContext>().NotificationOutboxes.AsNoTracking().SingleAsync(n => n.Id == id);
        }
        public async ValueTask DisposeAsync() { Worker.Dispose(); await Provider.DisposeAsync(); }
    }
    private sealed class Clock : IClock { public DateTime UtcNow { get; set; } = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc); }
    private sealed class Sender : IRealtimeNotifier
    {
        public readonly ConcurrentQueue<(string User, RealtimeNotificationEvent Event, CancellationToken Token)> Attempts = new();
        public Func<string, RealtimeNotificationEvent, CancellationToken, Task>? Send;
        public async Task SendNotificationToUserAsync(string userId, RealtimeNotificationEvent notification, CancellationToken cancellationToken = default)
        { Attempts.Enqueue((userId, notification, cancellationToken)); if (Send is not null) await Send(userId, notification, cancellationToken); }
    }
}
