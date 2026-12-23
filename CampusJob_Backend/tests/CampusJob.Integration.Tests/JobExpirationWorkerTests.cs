using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Jobs.Commands.AutoCompleteOverdueApplications;
using CampusJob.Application.Features.Jobs.Commands.ExpireOverdueJobs;
using CampusJob.Application.Features.Jobs.Commands.SendPostJobReviewReminders;
using CampusJob.Application.Features.Jobs.Queries.GetAutoCompletionCandidates;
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

public class JobExpirationWorkerTests
{
    // Registration requires a connection string, but these option checks never open a database.
    private static IConfigurationBuilder TestConfiguration() =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:MyCnn"] = "Server=localhost;Database=unused;User=test;"
        });

    [Fact]
    public void MissingConfigurationDefaultsToDisabledAndRegistersExactlyOneExistingWorker()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(TestConfiguration().Build());
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<ApplicationAutoCompletionOptions>>().Value;
        Assert.False(options.Enabled);
        Assert.Equal(50, options.BatchSize);
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IHostedService) &&
            descriptor.ImplementationType == typeof(JobExpirationWorker));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(501)]
    public void InvalidConfiguredBatchIsRejected(int size)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(TestConfiguration().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ApplicationAutoCompletion:Enabled"] = "true",
            ["ApplicationAutoCompletion:BatchSize"] = size.ToString()
        }).Build());
        using var provider = services.BuildServiceProvider();
        var error = Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<IOptions<ApplicationAutoCompletionOptions>>().Value);
        Assert.Contains(error.Failures, message => message.Contains("BatchSize"));
    }

    [Fact]
    public void ExplicitConfigurationBindsEnabledAndBatchSize()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(TestConfiguration().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ApplicationAutoCompletion:Enabled"] = "true",
            ["ApplicationAutoCompletion:BatchSize"] = "2"
        }).Build());
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<ApplicationAutoCompletionOptions>>().Value;
        Assert.True(options.Enabled);
        Assert.Equal(2, options.BatchSize);
    }

    [Fact]
    public async Task DisabledPolicyDoesNotScanOrCompleteButKeepsJobExpiryAndReminders()
    {
        await using var harness = new Harness(enabled: false);
        harness.Data.Items[2] = Item(2, ApplicationStatus.Completed);
        harness.Data.Items[2].Job.IsRemote = true;
        harness.Data.Items[2].CompletedAtUtc = DateTime.UtcNow.AddDays(-1);
        harness.Data.Items[3] = Item(3, ApplicationStatus.Completed);
        harness.Data.Items[3].Job.IsRemote = true;
        harness.Data.Items[3].CompletedAtUtc = DateTime.UtcNow.AddDays(-15);
        await harness.Worker.RunOnceAsync();
        Assert.Equal(JobStatus.Expired, harness.Data.Job.Status);
        Assert.Equal(ApplicationStatus.Confirmed, harness.Data.Items[1].Status);
        Assert.Empty(harness.Data.Scans);
        Assert.Empty(harness.Data.Attempts);
        Assert.Contains(harness.Data.Outbox, item => item.EventType == "POST_JOB_REVIEW_REMINDER" && item.ApplicationId == 2);
        Assert.DoesNotContain(harness.Data.Outbox, item => item.ApplicationId == 3);
        Assert.Equal(2, harness.Data.Sessions.Count);
        Assert.All(harness.Data.Sessions, session => Assert.True(session.Disposed));
    }

    [Fact]
    public async Task EnabledPolicyUsesFreshScopePerApplicationAndRemindsAfterCompletion()
    {
        await using var harness = new Harness();
        harness.Data.Items[2] = Item(2);
        harness.Data.AfterScan = () => harness.Data.Items[2].MoveToTestStatus(ApplicationStatus.NoShow);
        var project = Item(3, ApplicationStatus.Completed);
        project.Job.JobType = JobType.ProjectDeadline;
        project.JobTimeSlot = null;
        project.JobTimeSlotId = null;
        project.CompletedAtUtc = DateTime.UtcNow.AddDays(-1);
        harness.Data.Items[3] = project;
        await harness.Worker.RunOnceAsync();
        Assert.Equal(ApplicationStatus.Completed, harness.Data.Items[1].Status);
        Assert.Equal(ApplicationStatus.NoShow, harness.Data.Items[2].Status);
        Assert.Equal("AUTO_COMPLETED_AFTER_72H", Assert.Single(harness.Data.Histories).ReasonCode);
        Assert.Contains(harness.Data.Outbox, item => item.EventType == "APPLICATION_COMPLETED" && item.ApplicationId == 1);
        var reminder = Assert.Single(harness.Data.Outbox, item => item.EventType == "POST_JOB_REVIEW_REMINDER");
        Assert.Equal(3, reminder.ApplicationId);
        Assert.Contains("reminders", harness.Data.Events);
        Assert.True(harness.Data.Events.IndexOf("completed:1") < harness.Data.Events.IndexOf("reminders"));
        Assert.Equal(2, harness.Data.Attempts.Select(item => item.ScopeId).Distinct().Count());
        Assert.All(harness.Data.Sessions, session => Assert.True(session.Disposed));
        Assert.Contains(harness.Logger.Entries, entry =>
            Equals(entry.Fields.GetValueOrDefault("ScannedCount"), 2) &&
            Equals(entry.Fields.GetValueOrDefault("CompletedCount"), 1) &&
            Equals(entry.Fields.GetValueOrDefault("SkippedCount"), 1) &&
            Equals(entry.Fields.GetValueOrDefault("FailedCount"), 0));
    }

    [Fact]
    public async Task PoisonedCandidateDoesNotLeakStateOrStarveLaterBatchesAndIsRetriedAfterWrap()
    {
        await using var harness = new Harness(batchSize: 2);
        harness.Data.Items[2] = Item(2);
        harness.Data.Items[3] = Item(3);
        harness.Data.FailApplications.Add(1);
        await harness.Worker.RunOnceAsync();
        Assert.Equal(new long[] { 1, 2 }, harness.Data.Attempts.Select(item => item.ApplicationId));
        Assert.Equal(ApplicationStatus.Confirmed, harness.Data.Items[1].Status);
        Assert.Equal(ApplicationStatus.Completed, harness.Data.Items[2].Status);

        await harness.Worker.RunOnceAsync();
        Assert.Equal(ApplicationStatus.Completed, harness.Data.Items[3].Status);
        await harness.Worker.RunOnceAsync();
        Assert.Equal(new long[] { 1, 2, 3, 1 }, harness.Data.Attempts.Select(item => item.ApplicationId));
        Assert.Equal(new long[] { 0, 2, 0 }, harness.Data.Scans.Select(item => item.AfterId));
        Assert.All(harness.Data.Scans, scan => Assert.Equal(2, scan.Size));
        Assert.Equal(2, harness.Data.Histories.Count);
        Assert.Equal(2, harness.Data.Outbox.Count(item => item.EventType == "APPLICATION_COMPLETED"));
        Assert.Equal(2, harness.Data.RollbackCount);
        Assert.Equal(harness.Data.Attempts.Count, harness.Data.Attempts.Select(item => item.ScopeId).Distinct().Count());
        Assert.All(harness.Data.Sessions, session => Assert.True(session.Disposed));
        Assert.Contains(harness.Logger.Entries, entry => Equals(entry.Fields.GetValueOrDefault("ApplicationId"), 1L));
    }

    [Theory]
    [InlineData("expiry")]
    [InlineData("scan")]
    [InlineData("reminders")]
    public async Task IndependentStepFailureDoesNotSuppressOtherSteps(string step)
    {
        await using var harness = new Harness();
        harness.Data.FailStep = step;
        await harness.Worker.RunOnceAsync();
        Assert.Contains("expiry", harness.Data.Events);
        Assert.Contains("scan", harness.Data.Events);
        Assert.Contains("reminders", harness.Data.Events);
        Assert.Equal(step == "scan" ? ApplicationStatus.Confirmed : ApplicationStatus.Completed, harness.Data.Items[1].Status);
        Assert.Contains(harness.Logger.Entries, entry => entry.Level == LogLevel.Error);
        Assert.All(harness.Data.Sessions, session => Assert.True(session.Disposed));
    }

    [Fact]
    public async Task FailedScanCanBeRetriedOnNextPassWithoutSkippingCandidates()
    {
        await using var harness = new Harness();
        harness.Data.FailStep = "scan";
        await harness.Worker.RunOnceAsync();
        harness.Data.FailStep = null;
        await harness.Worker.RunOnceAsync();
        Assert.Equal(ApplicationStatus.Completed, harness.Data.Items[1].Status);
        Assert.Single(harness.Data.Histories);
        Assert.All(harness.Data.Scans, scan => Assert.Equal(0, scan.AfterId));
    }

    [Fact]
    public async Task PreCancelledPassDoesNotResolveAnyScope()
    {
        await using var harness = new Harness();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => harness.Worker.RunOnceAsync(new(true)));
        Assert.Empty(harness.Data.Sessions);
    }

    [Fact]
    public async Task CancellationDuringApplicationRollsBackAndStopsRemainingSteps()
    {
        await using var harness = new Harness();
        harness.Data.Items[2] = Item(2);
        using var cancellation = new CancellationTokenSource();
        harness.Data.OnOwnerLock = cancellation.Cancel;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => harness.Worker.RunOnceAsync(cancellation.Token));
        Assert.Single(harness.Data.Attempts);
        Assert.Equal(1, harness.Data.RollbackCount);
        Assert.Empty(harness.Data.Histories);
        Assert.DoesNotContain("reminders", harness.Data.Events);
        Assert.All(harness.Data.Sessions, session => Assert.True(session.Disposed));
    }

    [Fact]
    public async Task HostedWorkerStopsGracefullyDuringFiveMinuteDelay()
    {
        await using var harness = new Harness(enabled: false);
        await harness.Worker.StartAsync(CancellationToken.None);
        await harness.Data.RemindersReached.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await harness.Worker.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));
        await harness.Worker.ExecuteTask!;
        Assert.All(harness.Data.Sessions, session => Assert.True(session.Disposed));
    }

    [Fact]
    public async Task HostedWorkerStopsDuringCommandAndDisposesFailedScope()
    {
        await using var harness = new Harness();
        harness.Data.WaitForCancellationAtOwner = true;
        await harness.Worker.StartAsync(CancellationToken.None);
        await harness.Data.OwnerReached.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await harness.Worker.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));
        await harness.Worker.ExecuteTask!;
        Assert.Equal(1, harness.Data.RollbackCount);
        Assert.Empty(harness.Data.Histories);
        Assert.DoesNotContain("reminders", harness.Data.Events);
        Assert.All(harness.Data.Sessions, session => Assert.True(session.Disposed));
    }

    private static JobApplication Item(long id, ApplicationStatus status = ApplicationStatus.Confirmed)
    {
        var item = new JobApplication
        {
            Id = id, JobId = 10, JobTimeSlotId = id, JobSeekerId = "seeker-" + id,
            Job = new Job { Id = 10, RecruiterId = "recruiter", Title = "Test job" },
            JobSeeker = new JobSeeker { Id = "seeker-" + id, User = new User { Username = "candidate" } },
            JobTimeSlot = new JobTimeSlot { Id = id, WorkDate = new(2026, 11, 1), StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(15) }
        };
        item.MoveToTestStatus(status);
        return item;
    }

    private sealed class Harness : IAsyncDisposable
    {
        private readonly ServiceProvider _provider;
        public Data Data { get; } = new();
        public TestLogger Logger { get; } = new();
        public JobExpirationWorker Worker { get; }
        public Harness(bool enabled = true, int batchSize = 50)
        {
            var services = new ServiceCollection();
            services.AddSingleton(Data);
            services.AddSingleton<IClock>(Data);
            services.AddScoped<Session>();
            services.AddScoped<IApplicationRepository>(provider => provider.GetRequiredService<Session>());
            services.AddScoped<IJobRepository>(provider => provider.GetRequiredService<Session>());
            services.AddScoped<IJobSeekerCvRepository>(provider => provider.GetRequiredService<Session>());
            services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<Session>());
            services.AddScoped<ExpireOverdueJobsHandler>();
            services.AddScoped<GetAutoCompletionCandidatesHandler>();
            services.AddScoped<AutoCompleteOverdueApplicationsHandler>();
            services.AddScoped<SendPostJobReviewRemindersHandler>();
            _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            Worker = new(_provider.GetRequiredService<IServiceScopeFactory>(), Logger,
                Options.Create(new ApplicationAutoCompletionOptions { Enabled = enabled, BatchSize = batchSize }));
        }
        public async ValueTask DisposeAsync() { Worker.Dispose(); await _provider.DisposeAsync(); }
    }

    private sealed class Data : IClock
    {
        public DateTime UtcNow => new(2026, 11, 4, 8, 1, 0, DateTimeKind.Utc);
        public Dictionary<long, JobApplication> Items { get; } = new() { [1] = Item(1) };
        public Job Job { get; } = new() { Id = 10, Status = JobStatus.Open };
        public List<Session> Sessions { get; } = [];
        public List<(long ApplicationId, int ScopeId)> Attempts { get; } = [];
        public List<(long AfterId, int Size)> Scans { get; } = [];
        public List<string> Events { get; } = [];
        public List<ApplicationStatusHistory> Histories { get; } = [];
        public List<NotificationOutbox> Outbox { get; } = [];
        public HashSet<long> FailApplications { get; } = [];
        public string? FailStep { get; set; }
        public Action? AfterScan { get; set; }
        public Action? OnOwnerLock { get; set; }
        public bool WaitForCancellationAtOwner { get; set; }
        public int RollbackCount { get; set; }
        public TaskCompletionSource OwnerReached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource RemindersReached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class Session : IApplicationRepository, IJobRepository, IJobSeekerCvRepository, IUnitOfWork, IAsyncDisposable
    {
        private readonly Data _data;
        private readonly List<ApplicationStatusHistory> _histories = [];
        private readonly List<NotificationOutbox> _outbox = [];
        private JobApplication? _pending;
        private readonly int _scopeId;
        private bool _transaction;
        public bool Disposed { get; private set; }
        public Session(Data data) { _data = data; _scopeId = data.Sessions.Count; data.Sessions.Add(this); }
        public Task BeginTransactionAsync(CancellationToken cancellationToken) { _transaction = true; return Task.CompletedTask; }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
        {
            _data.Histories.AddRange(_histories); _data.Outbox.AddRange(_outbox); _histories.Clear(); _outbox.Clear();
            return Task.FromResult(1);
        }
        public async Task CommitTransactionAsync(CancellationToken cancellationToken)
        {
            Assert.True(_transaction);
            if (_data.FailApplications.Contains(_pending!.Id)) throw new InvalidOperationException("Injected completion failure.");
            _data.Items[_pending.Id] = _pending;
            _data.Events.Add("completed:" + _pending.Id);
            await SaveChangesAsync(cancellationToken);
        }
        public Task RollbackTransactionAsync(CancellationToken cancellationToken)
        { Assert.False(cancellationToken.IsCancellationRequested); _data.RollbackCount++; return Task.CompletedTask; }
        public async Task<JobSeeker?> GetForUpdateAsync(string owner, CancellationToken cancellationToken)
        {
            Assert.True(_transaction);
            var id = long.Parse(owner["seeker-".Length..]);
            _data.Attempts.Add((id, _scopeId));
            _data.OwnerReached.TrySetResult();
            _data.OnOwnerLock?.Invoke();
            if (_data.WaitForCancellationAtOwner) await Task.Delay(Timeout.Infinite, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return new JobSeeker { Id = owner };
        }
        public Task<JobApplication?> GetMyApplicationForUpdateAsync(long id, string owner, CancellationToken cancellationToken)
        {
            Assert.True(_data.Sessions.Where(session => session != this).All(session => session.Disposed));
            var persisted = _data.Items[id];
            _pending = Item(id, persisted.Status);
            return Task.FromResult<JobApplication?>(_pending);
        }
        public Task UpdateAsync(JobApplication item, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task AddStatusHistoryAsync(ApplicationStatusHistory history, CancellationToken cancellationToken)
        { _histories.Add(history); return Task.CompletedTask; }
        public Task AddNotificationWithOutboxAsync(Notification notice, NotificationOutbox outbox, CancellationToken cancellationToken)
        { _outbox.Add(outbox); return Task.CompletedTask; }
        public Task<IReadOnlyList<JobApplication>> GetConfirmedApplicationsOverdueForCompletionAsync(DateTime cutoff, int size, CancellationToken cancellationToken, long afterApplicationId)
        {
            _data.Events.Add("scan"); _data.Scans.Add((afterApplicationId, size));
            if (_data.FailStep == "scan") throw new InvalidOperationException("Injected scan failure.");
            var items = _data.Items.Values.Where(item => item.Id > afterApplicationId && ApplicationAutoCompletionPolicy.IsEligible(item, _data.UtcNow))
                .OrderBy(item => item.Id).Take(size).ToArray();
            _data.AfterScan?.Invoke();
            return Task.FromResult<IReadOnlyList<JobApplication>>(items);
        }
        public Task<IReadOnlyList<JobApplication>> GetCompletedApplicationsPendingReviewReminderAsync(DateTime cutoff, int size, CancellationToken cancellationToken)
        {
            _data.Events.Add("reminders"); _data.RemindersReached.TrySetResult();
            if (_data.FailStep == "reminders") throw new InvalidOperationException("Injected reminder failure.");
            return Task.FromResult<IReadOnlyList<JobApplication>>(_data.Items.Values.Where(item => item.Status == ApplicationStatus.Completed &&
                !_data.Outbox.Any(outbox => outbox.ApplicationId == item.Id && outbox.EventType == "POST_JOB_REVIEW_REMINDER")).Take(size).ToArray());
        }
        public Task<IReadOnlyList<Job>> GetOverdueOpenJobsAsync(DateTime cutoff, CancellationToken cancellationToken)
        {
            _data.Events.Add("expiry");
            if (_data.FailStep == "expiry") throw new InvalidOperationException("Injected expiry failure.");
            return Task.FromResult<IReadOnlyList<Job>>(_data.Job.Status == JobStatus.Open ? [_data.Job] : []);
        }
        public ValueTask DisposeAsync() { Disposed = true; return ValueTask.CompletedTask; }
        public Task<JobSeeker?> GetForReadAsync(string id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void Remove(JobSeekerCv cv) => throw new NotSupportedException();
        public Task<JobApplication?> GetByIdAsync(long id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<JobApplication>> GetBySeekerIdAsync(string id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<JobApplication>> GetByTimeSlotIdAsync(long id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task AddAsync(JobApplication item, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> HasAlreadyAppliedAsync(string id, long shift, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(IReadOnlyList<JobApplication> Items, int TotalCount)> GetJobCandidatesPagedAsync(long id, long? shift, ApplicationStatus? status, string? keyword, int page, int size, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<JobApplication?> GetCandidateApplicationDetailAsync(long job, long application, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Job?> IJobRepository.GetByIdAsync(long id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task AddAsync(Job item, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task UpdateAsync(Job item, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class TestLogger : ILogger<JobExpirationWorker>
    {
        public List<(LogLevel Level, IReadOnlyDictionary<string, object?> Fields)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> formatter)
        {
            var fields = state as IEnumerable<KeyValuePair<string, object?>>;
            Entries.Add((level, fields?.ToDictionary(pair => pair.Key, pair => pair.Value) ?? new()));
        }
    }
}
