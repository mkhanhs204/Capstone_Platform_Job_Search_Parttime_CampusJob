using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Offers.Commands.ExpireJobOffer;
using CampusJob.Application.Features.Offers.DTOs;
using CampusJob.Application.Features.Offers.Models;
using CampusJob.Application.Features.Offers.Queries.GetOfferExpirationCandidates;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure;
using CampusJob.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public class OfferExpirationWorkerTests
{
    private static readonly DateTime Due = new(2026, 11, 4, 0, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public async Task ExpiryUsesStrictTwelveHourBoundary(long delta, bool expected)
    {
        await using var h = new Harness();
        h.Data.Now = Due.AddTicks(delta);
        await using var scope = h.Provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ExpireJobOfferHandler>().HandleAsync(new(1, "owner"));
        Assert.Equal(expected, result.Value);
        Assert.Equal(expected ? ApplicationStatus.OfferExpired : ApplicationStatus.Offered, h.Data.Items[1].Status);
        Assert.Equal(expected ? 2 : 0, h.Data.Outbox.Count);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public async Task ExpiryHonorsEarlierVietnamShiftStart(long delta, bool expected)
    {
        await using var h = new Harness();
        var item = h.Data.Items[1];
        item.OfferedAtUtc = Due.AddHours(-1);
        item.JobTimeSlot.WorkDate = new(2026, 11, 4);
        item.JobTimeSlot.StartTime = TimeSpan.FromHours(7); // 00:00 UTC.
        item.JobTimeSlot.EndTime = TimeSpan.FromHours(9);
        item.OfferExpiresAtUtc = Due;
        h.Data.Now = Due.AddTicks(delta);
        await h.Worker.RunOnceAsync();
        Assert.Equal(expected ? ApplicationStatus.OfferExpired : ApplicationStatus.Offered, h.Data.Items[1].Status);
    }

    [Theory]
    [InlineData(ApplicationStatus.Pending)]
    [InlineData(ApplicationStatus.Confirmed)]
    [InlineData(ApplicationStatus.Declined)]
    [InlineData(ApplicationStatus.CancelledConflict)]
    [InlineData(ApplicationStatus.OfferExpired)]
    [InlineData(ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.Withdrawn)]
    [InlineData(ApplicationStatus.Completed)]
    [InlineData(ApplicationStatus.NoShow)]
    public async Task LockedCommandNeverOverwritesAnAlreadyChangedState(ApplicationStatus status)
    {
        await using var h = new Harness();
        h.Data.Items[1] = Item(1, status);
        await using var scope = h.Provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ExpireJobOfferHandler>().HandleAsync(new(1, "owner"));
        Assert.False(result.Value);
        Assert.Equal(status, h.Data.Items[1].Status);
        Assert.Empty(h.Data.History);
        Assert.Empty(h.Data.Outbox);
    }

    [Theory]
    [InlineData("missing-offered")]
    [InlineData("missing-expires")]
    [InlineData("extended")]
    [InlineData("invalid-shift")]
    [InlineData("future-offered")]
    public async Task InvalidTermsAreDiagnosedWithoutRepairOrSilentExpiry(string fault)
    {
        await using var h = new Harness();
        var item = h.Data.Items[1];
        switch (fault)
        {
            case "missing-offered": item.OfferedAtUtc = null; break;
            case "missing-expires": item.OfferExpiresAtUtc = null; break;
            case "extended": item.OfferExpiresAtUtc = Due.AddHours(1); break;
            case "invalid-shift": item.JobTimeSlot.EndTime = item.JobTimeSlot.StartTime; break;
            case "future-offered": item.OfferedAtUtc = Due.AddHours(1); item.OfferExpiresAtUtc = Due.AddHours(2); break;
        }
        await h.Worker.RunOnceAsync();
        Assert.Equal(ApplicationStatus.Offered, h.Data.Items[1].Status);
        Assert.Empty(h.Data.History);
        Assert.Empty(h.Data.Outbox);
        Assert.True(h.Data.Warnings > 0);
    }

    [Fact]
    public async Task ExpiryPreservesResponseAndCvFieldsQueuesBothRecipientsAndReadsClockAfterLock()
    {
        await using var h = new Harness();
        h.Data.Now = Due.AddTicks(-1);
        h.Data.OnLock = () => h.Data.Now = Due;
        await h.Worker.RunOnceAsync();
        var item = h.Data.Items[1];
        Assert.Equal(ApplicationStatus.OfferExpired, item.Status);
        Assert.Equal("OFFER_EXPIRED", item.StatusReason);
        Assert.Equal(Due, item.UpdatedAtUtc);
        Assert.Equal("submitted-cv", item.CvSnapshotUrl);
        Assert.Null(item.RespondedAtUtc);
        Assert.Null(item.ConfirmedAtUtc);
        var history = Assert.Single(h.Data.History);
        Assert.Null(history.ActorUserId);
        Assert.Equal("OFFERED", history.OldStatus);
        Assert.Equal("OFFER_EXPIRED", history.NewStatus);
        Assert.Equal(new[] { "owner", "recruiter" }, h.Data.Outbox.Select(row => row.RecipientUserId).Order());
        Assert.Equal(2, h.Data.Outbox.Select(row => row.EventKey).Distinct().Count());
        Assert.All(h.Data.Outbox, row => Assert.Equal(NotificationOutboxDeliveryStatus.Pending, row.DeliveryStatus));
        await h.Worker.RunOnceAsync();
        Assert.Single(h.Data.History);
        Assert.Equal(2, h.Data.Outbox.Count);
    }

    [Fact]
    public async Task WorkerUsesFreshScopesAndCursorToPassPoisonedRowsAndRetryAfterWrap()
    {
        await using var h = new Harness(2);
        h.Data.Items[2] = Item(2);
        h.Data.Items[3] = Item(3);
        h.Data.FailIds.Add(1);
        await h.Worker.RunOnceAsync();
        await h.Worker.RunOnceAsync();
        await h.Worker.RunOnceAsync();
        Assert.Equal(new long[] { 1, 2, 3, 1 }, h.Data.Attempts);
        Assert.Equal(new long[] { 0, 2, 0 }, h.Data.Cursors);
        Assert.Equal(ApplicationStatus.Offered, h.Data.Items[1].Status);
        Assert.Equal(ApplicationStatus.OfferExpired, h.Data.Items[2].Status);
        Assert.Equal(ApplicationStatus.OfferExpired, h.Data.Items[3].Status);
        Assert.Equal(2, h.Data.History.Count);
        Assert.Equal(4, h.Data.Outbox.Count);
        Assert.All(h.Data.Sessions, session => Assert.True(session.Disposed));
        Assert.Equal(2, h.Data.Rollbacks);
    }

    [Fact]
    public async Task WorkerRechecksStaleCandidateAndRecoversAfterScanFailure()
    {
        await using var h = new Harness();
        h.Data.FailScan = true;
        await h.Worker.RunOnceAsync();
        Assert.Empty(h.Data.Attempts);
        h.Data.FailScan = false;
        h.Data.AfterScan = () => h.Data.Items[1].MoveToTestStatus(ApplicationStatus.Confirmed);
        await h.Worker.RunOnceAsync();
        Assert.Equal(ApplicationStatus.Confirmed, h.Data.Items[1].Status);
        Assert.Empty(h.Data.History);
        Assert.Empty(h.Data.Outbox);
        Assert.All(h.Data.Sessions, session => Assert.True(session.Disposed));
    }

    [Fact]
    public async Task ShutdownWhileWaitingForLockRollsBackAndDisposesScope()
    {
        await using var h = new Harness();
        h.Data.WaitAtLock = true;
        await h.Worker.StartAsync(CancellationToken.None);
        await h.Data.LockReached.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await h.Worker.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
        await h.Worker.ExecuteTask!;
        Assert.Equal(1, h.Data.Rollbacks);
        Assert.Empty(h.Data.Outbox);
        Assert.All(h.Data.Sessions, session => Assert.True(session.Disposed));
    }

    [Fact]
    public void WorkerDefaultsToSixtySecondsAndOneRegistrationWithoutEnablingAutomaticCompletion()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(WorkerConfiguration().Build());
        using var provider = services.BuildServiceProvider();
        Assert.Equal(50, provider.GetRequiredService<IOptions<OfferExpirationOptions>>().Value.BatchSize);
        Assert.Equal(TimeSpan.FromSeconds(60), OfferExpirationWorker.ScanInterval);
        Assert.False(provider.GetRequiredService<IOptions<ApplicationAutoCompletionOptions>>().Value.Enabled);
        Assert.Single(services, row => row.ServiceType == typeof(IHostedService) && row.ImplementationType == typeof(OfferExpirationWorker));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(501)]
    public void InvalidBatchConfigurationIsRejected(int size)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(WorkerConfiguration().AddInMemoryCollection(new Dictionary<string, string?>
        { ["OfferExpiration:BatchSize"] = size.ToString() }).Build());
        using var provider = services.BuildServiceProvider();
        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<OfferExpirationOptions>>().Value);
    }

    private static IConfigurationBuilder WorkerConfiguration() =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:MyCnn"] = "Server=localhost;Database=unused;"
        });

    private static JobApplication Item(long id, ApplicationStatus status = ApplicationStatus.Offered)
    {
        var item = new JobApplication { Id = id, JobId = 10, JobSeekerId = "owner", JobTimeSlotId = id,
            OfferedAtUtc = Due.AddHours(-12), OfferExpiresAtUtc = Due, CvSnapshotUrl = "submitted-cv",
            Job = new Job { Id = 10, RecruiterId = "recruiter", Title = "Test job" },
            JobTimeSlot = new JobTimeSlot { Id = id, JobId = 10, WorkDate = new(2026, 11, 5),
                StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12), Vacancies = 1 } };
        item.MoveToTestStatus(status);
        return item;
    }

    private sealed class Harness : IAsyncDisposable
    {
        public Data Data { get; } = new();
        public ServiceProvider Provider { get; }
        public OfferExpirationWorker Worker { get; }
        public Harness(int batch = 50)
        {
            var services = new ServiceCollection();
            services.AddSingleton(Data);
            services.AddSingleton<IClock>(Data);
            services.AddSingleton<ILogger<ExpireJobOfferHandler>>(new CaptureLogger<ExpireJobOfferHandler>(Data));
            services.AddScoped<Session>();
            services.AddScoped<IApplicationRepository>(p => p.GetRequiredService<Session>());
            services.AddScoped<IUnitOfWork>(p => p.GetRequiredService<Session>());
            services.AddScoped<ExpireJobOfferHandler>();
            services.AddScoped<GetOfferExpirationCandidatesHandler>();
            Provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            Worker = new(Provider.GetRequiredService<IServiceScopeFactory>(), new CaptureLogger<OfferExpirationWorker>(Data),
                Options.Create(new OfferExpirationOptions { BatchSize = batch }));
        }
        public async ValueTask DisposeAsync() { Worker.Dispose(); await Provider.DisposeAsync(); }
    }
    private sealed class Data : IClock
    {
        public DateTime Now { get; set; } = Due;
        public DateTime UtcNow => Now;
        public Dictionary<long, JobApplication> Items { get; } = new() { [1] = Item(1) };
        public List<Session> Sessions { get; } = [];
        public List<ApplicationStatusHistory> History { get; } = [];
        public List<NotificationOutbox> Outbox { get; } = [];
        public List<long> Cursors { get; } = [];
        public List<long> Attempts { get; } = [];
        public HashSet<long> FailIds { get; } = [];
        public bool FailScan { get; set; }
        public bool WaitAtLock { get; set; }
        public Action? OnLock { get; set; }
        public Action? AfterScan { get; set; }
        public int Rollbacks { get; set; }
        public int Warnings { get; set; }
        public TaskCompletionSource LockReached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    private sealed class Session(Data data) : IApplicationRepository, IUnitOfWork, IAsyncDisposable
    {
        private JobApplication? _item;
        private readonly List<ApplicationStatusHistory> _history = [];
        private readonly List<NotificationOutbox> _outbox = [];
        public bool Disposed { get; private set; }
        public Task BeginReadCommittedTransactionAsync(CancellationToken token) => Task.CompletedTask;
        public async Task<OfferMutationSnapshot> GetOfferMutationSnapshotAsync(string owner, long id, CancellationToken token)
        {
            Assert.All(data.Sessions, previous => Assert.True(previous.Disposed));
            data.Sessions.Add(this);
            data.Attempts.Add(id);
            data.LockReached.TrySetResult();
            data.OnLock?.Invoke();
            if (data.WaitAtLock) await Task.Delay(Timeout.Infinite, token);
            var source = data.Items.GetValueOrDefault(id);
            if (source is null || source.JobSeekerId != owner) return new([], [], []);
            _item = Item(id, source.Status);
            _item.JobTimeSlot = source.JobTimeSlot;
            _item.OfferedAtUtc = source.OfferedAtUtc;
            _item.OfferExpiresAtUtc = source.OfferExpiresAtUtc;
            return new([_item], [_item.JobTimeSlot], []);
        }
        public Task<IReadOnlyList<OfferExpirationCandidateDto>> GetOfferExpirationCandidatesAsync(DateTime now, int size, long after, CancellationToken token)
        {
            data.Sessions.Add(this);
            data.Cursors.Add(after);
            if (data.FailScan) throw new InvalidOperationException("Injected scan failure.");
            var result = data.Items.Values.Where(row => row.Id > after && row.Status == ApplicationStatus.Offered)
                .OrderBy(row => row.Id).Take(size).Select(row => new OfferExpirationCandidateDto(row.Id, row.JobSeekerId)).ToArray();
            data.AfterScan?.Invoke();
            return Task.FromResult<IReadOnlyList<OfferExpirationCandidateDto>>(result);
        }
        public Task UpdateAsync(JobApplication item, CancellationToken token) => Task.CompletedTask;
        public Task AddStatusHistoryAsync(ApplicationStatusHistory history, CancellationToken token) { _history.Add(history); return Task.CompletedTask; }
        public Task AddNotificationWithOutboxAsync(Notification notice, NotificationOutbox outbox, CancellationToken token) { _outbox.Add(outbox); return Task.CompletedTask; }
        public Task CommitTransactionAsync(CancellationToken token)
        {
            if (data.FailIds.Contains(_item!.Id)) throw new InvalidOperationException("Injected commit failure.");
            data.Items[_item.Id] = _item;
            data.History.AddRange(_history);
            data.Outbox.AddRange(_outbox);
            return Task.CompletedTask;
        }
        public Task RollbackTransactionAsync(CancellationToken token) { Assert.False(token.IsCancellationRequested); data.Rollbacks++; return Task.CompletedTask; }
        public ValueTask DisposeAsync() { Disposed = true; return ValueTask.CompletedTask; }
        public Task BeginTransactionAsync(CancellationToken token) => throw new NotSupportedException();
        public Task<int> SaveChangesAsync(CancellationToken token) => throw new NotSupportedException();
        public Task<JobApplication?> GetByIdAsync(long id, CancellationToken token) => throw new NotSupportedException();
        public Task<IReadOnlyList<JobApplication>> GetBySeekerIdAsync(string id, CancellationToken token) => throw new NotSupportedException();
        public Task<IReadOnlyList<JobApplication>> GetByTimeSlotIdAsync(long id, CancellationToken token) => throw new NotSupportedException();
        public Task AddAsync(JobApplication item, CancellationToken token) => throw new NotSupportedException();
        public Task<bool> HasAlreadyAppliedAsync(string id, long shift, CancellationToken token) => throw new NotSupportedException();
        public Task<(IReadOnlyList<JobApplication> Items, int TotalCount)> GetJobCandidatesPagedAsync(long id, long? shift, ApplicationStatus? status, string? keyword, int page, int size, CancellationToken token) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(IReadOnlyCollection<string> ids, CancellationToken token) => throw new NotSupportedException();
        public Task<JobApplication?> GetCandidateApplicationDetailAsync(long job, long id, CancellationToken token) => throw new NotSupportedException();
    }
    private sealed class CaptureLogger<T>(Data data) : ILogger<T>
    {
        public bool IsEnabled(LogLevel level) => true;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> formatter)
        { if (level == LogLevel.Warning) data.Warnings++; }
    }
}
