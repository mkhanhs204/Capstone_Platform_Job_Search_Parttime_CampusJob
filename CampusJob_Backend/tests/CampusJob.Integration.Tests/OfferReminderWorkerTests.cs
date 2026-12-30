using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Offers;
using CampusJob.Application.Features.Offers.Commands.SendOfferReminder;
using CampusJob.Application.Features.Offers.DTOs;
using CampusJob.Application.Features.Offers.Models;
using CampusJob.Application.Features.Offers.Queries.GetOfferReminderCandidates;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public class OfferReminderWorkerTests
{
    // 18:00 giờ Việt Nam ngày 04/11; lời mời gửi lúc 09:00.
    private static readonly DateTime Deadline = new(2026, 11, 4, 11, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Due = Deadline.AddMinutes(-15);

    [Fact]
    public async Task SendsOneNotificationAndOneOutboxRowWithoutTouchingTheApplication()
    {
        await using var h = new Harness();
        var updatedAt = h.Data.Items[1].UpdatedAtUtc;
        await h.Worker.RunOnceAsync();
        await h.Worker.RunOnceAsync();

        var notice = Assert.Single(h.Data.Notices);
        var outbox = Assert.Single(h.Data.Outbox);
        Assert.Equal("owner", notice.UserId);
        Assert.Equal("JOB_OFFER_REMINDER", notice.NotificationType);
        Assert.Equal("Sắp hết hạn trả lời lời mời", notice.Title);
        Assert.Contains("'Test job' trước 18:00 ngày 04/11", notice.Content);
        Assert.Equal("OFFER_REMINDER", outbox.EventType);
        Assert.Equal("OFFER_REMINDER:1:202611041100:T15", outbox.EventKey);
        Assert.Contains("/applications?tab=offers", outbox.Payload);
        Assert.Equal(NotificationOutboxDeliveryStatus.Pending, outbox.DeliveryStatus);
        Assert.Equal(ApplicationStatus.Offered, h.Data.Items[1].Status);
        Assert.Equal(updatedAt, h.Data.Items[1].UpdatedAtUtc);
    }

    [Theory]
    [InlineData("answered")]
    [InlineData("expired")]
    [InlineData("other-owner")]
    [InlineData("already-sent")]
    [InlineData("invalid-deadline")]
    [InlineData("not-due")]
    public async Task LockedCommandSendsNothingWhenTheReminderNoLongerApplies(string reason)
    {
        await using var h = new Harness();
        var item = h.Data.Items[1];
        var owner = "owner";
        switch (reason)
        {
            case "answered": h.Data.Items[1] = Item(1, ApplicationStatus.Confirmed); break;
            case "expired": h.Data.Now = Deadline; break;
            case "other-owner": owner = "someone-else"; break;
            case "already-sent": h.Data.SentKeys.Add("OFFER_REMINDER:1:202611041100:T15"); break;
            case "invalid-deadline": item.OfferExpiresAtUtc = item.OfferedAtUtc!.Value.AddHours(13); break;
            case "not-due": h.Data.Now = Due.AddTicks(-1); break;
        }

        await using var scope = h.Provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<SendOfferReminderHandler>().HandleAsync(new(1, owner));

        Assert.False(result.Value);
        Assert.Empty(h.Data.Outbox);
        Assert.Equal(1, h.Data.Rollbacks);
    }

    [Fact]
    public async Task ClockIsReadAfterTheLockAndAFailedCommitDoesNotBlockLaterOffers()
    {
        await using var h = new Harness();
        h.Data.Items[2] = Item(2);
        h.Data.FailIds.Add(1);

        await h.Worker.RunOnceAsync();

        Assert.Equal("OFFER_REMINDER:2:202611041100:T15", Assert.Single(h.Data.Outbox).EventKey);
        Assert.Equal(1, h.Data.Rollbacks);

        h.Data.FailIds.Clear();
        h.Data.OnLock = () => h.Data.Now = Deadline;
        await h.Worker.RunOnceAsync();
        Assert.Single(h.Data.Outbox);
    }

    [Fact]
    public async Task OnePassReadsEveryPageEvenWhenAPageHasNothingDue()
    {
        await using var h = new Harness(batch: 2);
        h.Data.Items[1] = NotDue(1);
        h.Data.Items[2] = NotDue(2);
        h.Data.Items[3] = Item(3);
        h.Data.Items[4] = Item(4);
        h.Data.Items[5] = Item(5);

        await h.Worker.RunOnceAsync();

        Assert.Equal(new long[] { 0, 2, 4 }, h.Data.Cursors);
        Assert.Equal(3, h.Data.Outbox.Count);
    }

    [Fact]
    public async Task RepositoryScanKeepsOnlyOpenOffersInTheWindowWithTheirSentKeys()
    {
        await using var context = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var rows = Enumerable.Range(1, 5).Select(id => Item(id)).ToArray();
        rows[1].OfferExpiresAtUtc = Due; // Đã hết hạn tại thời điểm quét.
        rows[2].OfferExpiresAtUtc = Due.AddHours(9); // Ngoài khoảng nhìn trước.
        rows[3].MoveToTestStatus(ApplicationStatus.Declined);
        foreach (var row in rows) row.Job = null!; // Năm đơn cùng một việc; truy vấn không cần đồ thị.
        context.Applications.AddRange(rows);
        context.NotificationOutboxes.Add(new NotificationOutbox
        {
            Id = 1, ApplicationId = 1, EventType = "OFFER_REMINDER", EventKey = "OFFER_REMINDER:1:x", RecipientUserId = "owner",
            Payload = "{}"
        });
        context.ShiftPairs.Add(new ShiftPair { Id = 1, JobSeekerId = "owner", PrimaryApplicationId = 1,
            SecondaryApplicationId = 5, SecondaryReminderEnabled = true, PrimaryLeaveAtUtc = Due });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var repository = new ApplicationRepository(context);

        var scanned = await repository.GetOfferReminderScanRowsAsync(Due, Due.AddMinutes(510), 10, 0);

        Assert.Equal(new long[] { 1, 5 }, scanned.Select(row => row.ApplicationId));
        Assert.Equal("OFFER_REMINDER:1:x", Assert.Single(scanned[0].SentEventKeys));
        Assert.Equal(DateTimeKind.Utc, scanned[0].OfferExpiresAtUtc.Kind);
        var secondary = Assert.Single(scanned[1].Pairs!);
        Assert.Equal((false, ApplicationStatus.Offered, true), (secondary.IsPrimary, secondary.PrimaryStatus, secondary.SecondaryReminderEnabled));
        Assert.Equal(DateTimeKind.Utc, secondary.PrimaryLeaveAtUtc!.Value.Kind);
        Assert.True(await repository.HasOutboxEventAsync("OFFER_REMINDER:1:x"));
        Assert.False(await repository.HasOutboxEventAsync("OFFER_REMINDER:5:x"));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task APairedSecondShiftIsRemindedOnlyWhenAskedAndByTheLeaveTime()
    {
        await using var h = new Harness();
        // Đơn 1 là ca 2 đang chờ trả lời; đơn 2 (ca 1) vẫn còn mở nên mặc định không nhắc.
        h.Data.Items[2] = Item(2, ApplicationStatus.Pending);
        var pair = new ShiftPair { Id = 1, JobSeekerId = "owner", PrimaryApplicationId = 2, SecondaryApplicationId = 1,
            SecondaryLeaveAtUtc = Due.AddMinutes(10) };
        h.Data.PairRows.Add(pair);

        await h.Worker.RunOnceAsync();
        Assert.Empty(h.Data.Notices);

        pair.SecondaryReminderEnabled = true;
        await h.Worker.RunOnceAsync();
        await h.Worker.RunOnceAsync();

        Assert.Contains("để kịp xuất phát", Assert.Single(h.Data.Notices).Content);
    }

    [Fact]
    public async Task AfterTheLeaveTimeAnUnansweredOfferIsStillRemindedOnce()
    {
        await using var h = new Harness();
        h.Data.PairRows.Add(new ShiftPair { Id = 1, JobSeekerId = "owner", PrimaryApplicationId = 1, SecondaryApplicationId = 2,
            PrimaryLeaveAtUtc = Due.AddMinutes(-5) });

        await h.Worker.RunOnceAsync();
        await h.Worker.RunOnceAsync();

        Assert.StartsWith("Đã đến giờ xuất phát", Assert.Single(h.Data.Notices).Content);
    }

    [Fact]
    public void WorkerIsRegisteredOnceAndRejectsAnInvalidBatchSize()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(Configuration("0").Build());
        using var provider = services.BuildServiceProvider();
        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<OfferReminderOptions>>().Value);
        Assert.Single(services, row => row.ServiceType == typeof(IHostedService) && row.ImplementationType == typeof(OfferReminderWorker));
        Assert.Equal(TimeSpan.FromSeconds(60), OfferReminderWorker.ScanInterval);
    }

    private static IConfigurationBuilder Configuration(string batchSize) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:MyCnn"] = "Server=localhost;Database=unused;",
            ["OfferReminder:BatchSize"] = batchSize
        });

    private static JobApplication Item(long id, ApplicationStatus status = ApplicationStatus.Offered)
    {
        var item = new JobApplication { Id = id, JobId = 10, JobSeekerId = "owner", JobTimeSlotId = id,
            OfferedAtUtc = Deadline.AddHours(-9), OfferExpiresAtUtc = Deadline,
            Job = new Job { Id = 10, RecruiterId = "recruiter", Title = "Test job" },
            JobTimeSlot = new JobTimeSlot { Id = id, JobId = 10, WorkDate = new(2026, 11, 5),
                StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12), Vacancies = 1 } };
        item.MoveToTestStatus(status);
        return item;
    }

    private static JobApplication NotDue(long id)
    {
        var item = Item(id);
        item.OfferExpiresAtUtc = Deadline.AddHours(2);
        return item;
    }

    private sealed class Harness : IAsyncDisposable
    {
        public Data Data { get; } = new();
        public ServiceProvider Provider { get; }
        public OfferReminderWorker Worker { get; }

        public Harness(int batch = 50)
        {
            var services = new ServiceCollection();
            services.AddSingleton(Data);
            services.AddSingleton<IClock>(Data);
            services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
            services.AddScoped<Session>();
            services.AddScoped<IApplicationRepository>(p => p.GetRequiredService<Session>());
            services.AddScoped<IUnitOfWork>(p => p.GetRequiredService<Session>());
            services.AddScoped<IShiftPairRepository, Pairs>();
            services.AddScoped<SendOfferReminderHandler>();
            services.AddScoped<GetOfferReminderCandidatesHandler>();
            Provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            Worker = new(Provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<OfferReminderWorker>.Instance,
                Options.Create(new OfferReminderOptions { BatchSize = batch }));
        }

        public async ValueTask DisposeAsync() { Worker.Dispose(); await Provider.DisposeAsync(); }
    }

    private sealed class Data : IClock
    {
        public DateTime Now { get; set; } = Due;
        public DateTime UtcNow => Now;
        public Dictionary<long, JobApplication> Items { get; } = new() { [1] = Item(1) };
        public List<Notification> Notices { get; } = [];
        public List<NotificationOutbox> Outbox { get; } = [];
        public HashSet<string> SentKeys { get; } = [];
        public List<long> Cursors { get; } = [];
        public HashSet<long> FailIds { get; } = [];
        public Action? OnLock { get; set; }
        public int Rollbacks { get; set; }
        public List<ShiftPair> PairRows { get; } = [];
    }

    private sealed class Pairs(Data data) : IShiftPairRepository
    {
        public Task<IReadOnlyList<ShiftPair>> GetByApplicationAsync(long id, string owner, CancellationToken token) =>
            Task.FromResult<IReadOnlyList<ShiftPair>>(data.PairRows.Where(x => x.JobSeekerId == owner &&
                (x.PrimaryApplicationId == id || x.SecondaryApplicationId == id)).ToArray());

        public Task<ShiftPair?> GetBySecondaryAsync(long id, CancellationToken token) => throw new NotSupportedException();
        public Task<ShiftPair?> GetOwnedAsync(long id, string owner, CancellationToken token) => throw new NotSupportedException();
        public Task AddAsync(ShiftPair pair, CancellationToken token) => throw new NotSupportedException();
        public Task RemoveAsync(ShiftPair pair, CancellationToken token) => throw new NotSupportedException();
        public Task<IReadOnlyList<ShiftPairScanRow>> GetPendingOutcomesAsync(int size, long after, CancellationToken token) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<ShiftPairScanRow>> GetOpenPairsAsync(int size, long after, CancellationToken token) =>
            throw new NotSupportedException();
    }

    private sealed class Session(Data data) : IApplicationRepository, IUnitOfWork
    {
        private long _lockedId;
        private Notification? _notice;
        private NotificationOutbox? _outbox;

        public Task BeginReadCommittedTransactionAsync(CancellationToken token) => Task.CompletedTask;

        public Task<OfferMutationSnapshot> GetOfferMutationSnapshotAsync(string owner, long id, CancellationToken token)
        {
            _lockedId = id;
            data.OnLock?.Invoke();
            var item = data.Items.GetValueOrDefault(id);
            return Task.FromResult<OfferMutationSnapshot>(item is null || item.JobSeekerId != owner
                ? new([], [], [])
                // Như ảnh chụp thật: đơn đang xét cùng mọi đơn còn mở của ứng viên.
                : new(data.Items.Values.Where(row => row.JobSeekerId == owner && (row.Id == id || row.Status
                    is ApplicationStatus.Pending or ApplicationStatus.Offered or ApplicationStatus.Confirmed)).ToArray(),
                    [item.JobTimeSlot], []));
        }

        public Task<IReadOnlyList<OfferReminderScanRow>> GetOfferReminderScanRowsAsync(DateTime now, DateTime latest, int size,
            long after, CancellationToken token)
        {
            data.Cursors.Add(after);
            var rows = data.Items.Values
                .Where(row => row.Id > after && row.Status == ApplicationStatus.Offered &&
                    row.OfferExpiresAtUtc > now && row.OfferExpiresAtUtc <= latest)
                .OrderBy(row => row.Id).Take(size)
                .Select(row => new OfferReminderScanRow(row.Id, row.JobSeekerId, row.OfferedAtUtc!.Value,
                    row.OfferExpiresAtUtc!.Value, data.SentKeys.ToArray(),
                    data.PairRows.Where(x => x.PrimaryApplicationId == row.Id || x.SecondaryApplicationId == row.Id)
                        .Select(x => new ReminderPair(x.PrimaryApplicationId == row.Id,
                            data.Items.GetValueOrDefault(x.PrimaryApplicationId)?.Status ?? ApplicationStatus.Rejected,
                            x.PrimaryLeaveAtUtc, x.SecondaryLeaveAtUtc, x.SecondaryReminderEnabled)).ToArray()))
                .ToArray();
            return Task.FromResult<IReadOnlyList<OfferReminderScanRow>>(rows);
        }

        public Task<bool> HasOutboxEventAsync(string eventKey, CancellationToken token) =>
            Task.FromResult(data.SentKeys.Contains(eventKey));

        public Task AddNotificationWithOutboxAsync(Notification notice, NotificationOutbox outbox, CancellationToken token)
        {
            _notice = notice;
            _outbox = outbox;
            return Task.CompletedTask;
        }

        public Task CommitTransactionAsync(CancellationToken token)
        {
            if (data.FailIds.Contains(_lockedId)) throw new InvalidOperationException("Injected commit failure.");
            data.Notices.Add(_notice!);
            data.Outbox.Add(_outbox!);
            data.SentKeys.Add(_outbox!.EventKey);
            return Task.CompletedTask;
        }

        public Task RollbackTransactionAsync(CancellationToken token) { data.Rollbacks++; return Task.CompletedTask; }

        public Task BeginTransactionAsync(CancellationToken token) => throw new NotSupportedException();
        public Task<int> SaveChangesAsync(CancellationToken token) => throw new NotSupportedException();
        public Task<JobApplication?> GetByIdAsync(long id, CancellationToken token) => throw new NotSupportedException();
        public Task<IReadOnlyList<JobApplication>> GetBySeekerIdAsync(string id, CancellationToken token) => throw new NotSupportedException();
        public Task<IReadOnlyList<JobApplication>> GetByTimeSlotIdAsync(long id, CancellationToken token) => throw new NotSupportedException();
        public Task AddAsync(JobApplication item, CancellationToken token) => throw new NotSupportedException();
        public Task UpdateAsync(JobApplication item, CancellationToken token) => throw new NotSupportedException();
        public Task<bool> HasAlreadyAppliedAsync(string id, long shift, CancellationToken token) => throw new NotSupportedException();
        public Task<(IReadOnlyList<JobApplication> Items, int TotalCount)> GetJobCandidatesPagedAsync(long id, long? shift, ApplicationStatus? status, string? keyword, int page, int size, CancellationToken token) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(IReadOnlyCollection<string> ids, CancellationToken token) => throw new NotSupportedException();
        public Task<JobApplication?> GetCandidateApplicationDetailAsync(long job, long id, CancellationToken token) => throw new NotSupportedException();
    }
}
