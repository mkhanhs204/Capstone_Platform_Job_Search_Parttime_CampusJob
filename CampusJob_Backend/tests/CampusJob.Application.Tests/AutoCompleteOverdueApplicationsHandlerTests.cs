using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Jobs.Commands.AutoCompleteOverdueApplications;
using CampusJob.Application.Features.Jobs.Queries.GetAutoCompletionCandidates;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Events;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class AutoCompleteOverdueApplicationsHandlerTests
{
    // 2026-11-01 15:00 Vietnam = 08:00 UTC; completion is due on Nov 4 at 08:00 UTC.
    private static readonly DateTime Due = new(2026, 11, 4, 8, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public async Task UsesExactSeventyTwoHourBoundaryInVietnamTime(int deltaTicks, bool expected)
    {
        var store = new Store { Now = Due.AddTicks(deltaTicks) };
        var result = await store.Handler().HandleAsync(new(42, "seeker"));
        Assert.Equal(expected, result.Value);
        Assert.Equal(expected ? ApplicationStatus.Completed : ApplicationStatus.Confirmed, store.Item!.Status);
        Assert.Equal(expected ? 1 : 0, store.Commits);
        Assert.Equal(expected ? 0 : 1, store.Rollbacks);
        Assert.Equal(expected ? 1 : 0, store.Histories.Count);
    }

    [Fact]
    public async Task CompletionIsAtomicSystemActionWithHoangsEventContractAndSingleClock()
    {
        var store = new Store();
        Assert.True((await store.Handler().HandleAsync(new(42, "seeker"))).Value);
        var item = store.Item!;
        Assert.Equal(store.Now, item.CompletedAtUtc);
        Assert.Equal(store.Now, item.UpdatedAtUtc);
        Assert.Equal("AUTO_COMPLETED_AFTER_72H", item.StatusReason);
        Assert.Equal("submitted-cv", item.CvSnapshotUrl);
        Assert.Equal(store.Now, Assert.IsType<ApplicationStatusChangedEvent>(Assert.Single(item.DomainEvents)).OccurredOnUtc);
        var history = Assert.Single(store.Histories);
        Assert.Null(history.ActorUserId);
        Assert.Equal("CONFIRMED", history.OldStatus);
        Assert.Equal("COMPLETED", history.NewStatus);
        Assert.Equal("AUTO_COMPLETED_AFTER_72H", history.ReasonCode);
        Assert.Equal(store.Now, history.CreatedAtUtc);
        var notification = Assert.Single(store.Notifications);
        Assert.Equal("seeker", notification.UserId);
        Assert.Equal("SHIFT_COMPLETED", notification.NotificationType);
        Assert.False(notification.IsRead);
        Assert.Equal("Ca làm đã được tự động hoàn thành", notification.Title);
        Assert.Equal("Ca làm của công việc 'Test job' ngày 01/11/2026 đã được hệ thống tự động đánh dấu hoàn thành sau 72 giờ kể từ khi kết thúc ca.", notification.Content);
        var outbox = Assert.Single(store.Outbox);
        Assert.Equal("APP_STATUS:42:COMPLETED", outbox.EventKey);
        Assert.Equal("APPLICATION_COMPLETED", outbox.EventType);
        Assert.Equal("seeker", outbox.RecipientUserId);
        Assert.Equal(NotificationOutboxDeliveryStatus.Pending, outbox.DeliveryStatus);
        Assert.Equal(store.Now, outbox.CreatedAtUtc);
        using var payload = JsonDocument.Parse(outbox.Payload);
        Assert.True(payload.RootElement.GetProperty("autoCompleted").GetBoolean());
        Assert.Equal(store.Now, payload.RootElement.GetProperty("completedAtUtc").GetDateTime());
        Assert.False(payload.RootElement.TryGetProperty("cvSnapshotUrl", out _));
        Assert.Equal(new[] { "begin", "owner", "application", "update", "history", "outbox", "commit" }, store.Calls);
        Assert.Equal(0, store.DirectSaves);
    }

    [Theory]
    [InlineData(ApplicationStatus.Pending)]
    [InlineData(ApplicationStatus.Offered)]
    [InlineData(ApplicationStatus.Declined)]
    [InlineData(ApplicationStatus.OfferExpired)]
    [InlineData(ApplicationStatus.CancelledConflict)]
    [InlineData(ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.Withdrawn)]
    [InlineData(ApplicationStatus.Completed)]
    [InlineData(ApplicationStatus.NoShow)]
    public async Task OtherPersistedStatesAreNeverOverwritten(ApplicationStatus state)
    {
        var store = new Store { Item = Store.CreateItem(state) };
        var before = store.Item!.UpdatedAtUtc;
        Assert.False((await store.Handler().HandleAsync(new(42, "seeker"))).Value);
        Assert.Equal(state, store.Item.Status);
        Assert.Equal(before, store.Item.UpdatedAtUtc);
        AssertNoWrites(store);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("owner")]
    [InlineData("foreign")]
    [InlineData("shift")]
    [InlineData("date")]
    [InlineData("negative-start")]
    [InlineData("end-24h")]
    [InlineData("same-time")]
    [InlineData("overnight")]
    public async Task MissingOrInvalidDataIsSkippedWithoutPartialWrites(string scenario)
    {
        var store = new Store();
        switch (scenario)
        {
            case "missing": store.Item = null; break;
            case "owner": store.Owner = null; break;
            case "foreign": store.Item!.JobSeekerId = "other"; break;
            case "shift": store.Item!.JobTimeSlot = null!; break;
            case "date": store.Item!.JobTimeSlot.WorkDate = DateOnly.MinValue; break;
            case "negative-start": store.Item!.JobTimeSlot.StartTime = TimeSpan.FromTicks(-1); break;
            case "end-24h": store.Item!.JobTimeSlot.EndTime = TimeSpan.FromDays(1); break;
            case "same-time": store.Item!.JobTimeSlot.StartTime = store.Item.JobTimeSlot.EndTime; break;
            case "overnight": store.Item!.JobTimeSlot.StartTime = TimeSpan.FromHours(23); break;
        }
        Assert.False((await store.Handler().HandleAsync(new(42, "seeker"))).Value);
        AssertNoWrites(store);
    }

    [Fact]
    public async Task ReadsClockAfterLocksAndUsesFreshStatusRatherThanScanStatus()
    {
        var store = new Store { Now = Due.AddTicks(-1) };
        store.AfterOwnerLock = () => store.Now = Due;
        Assert.True((await store.Handler().HandleAsync(new(42, "seeker"))).Value);

        var stale = new Store();
        stale.AfterOwnerLock = () => stale.Item!.MoveToTestStatus(ApplicationStatus.NoShow);
        Assert.False((await stale.Handler().HandleAsync(new(42, "seeker"))).Value);
        AssertNoWrites(stale);
    }

    [Fact]
    public async Task RepeatedInvocationDoesNotRepeatHistoryOrOutbox()
    {
        var store = new Store();
        Assert.True((await store.Handler().HandleAsync(new(42, "seeker"))).Value);
        Assert.False((await store.Handler().HandleAsync(new(42, "seeker"))).Value);
        Assert.Single(store.Histories);
        Assert.Single(store.Notifications);
        Assert.Single(store.Outbox);
        Assert.Equal(1, store.Commits);
    }

    [Theory]
    [InlineData("history")]
    [InlineData("outbox")]
    [InlineData("commit")]
    public async Task FailureRollsBackWithIndependentTokenAndPreservesOriginalError(string point)
    {
        var store = new Store { FailAt = point, RollbackFails = true };
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => store.Handler().HandleAsync(new(42, "seeker")));
        Assert.Same(store.Failure, error);
        Assert.Equal(1, store.Rollbacks);
        Assert.False(store.RollbackToken.IsCancellationRequested);
        Assert.Equal(0, store.Commits);
    }

    [Fact]
    public async Task CancellationWhileWaitingStillRollsBack()
    {
        using var cancellation = new CancellationTokenSource();
        var store = new Store { AfterOwnerLock = cancellation.Cancel };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.Handler().HandleAsync(new(42, "seeker"), cancellation.Token));
        Assert.Equal(1, store.Rollbacks);
        Assert.NotEqual(cancellation.Token, store.RollbackToken);
        Assert.False(store.RollbackToken.IsCancellationRequested);
        AssertNoWrites(store);
    }

    [Theory]
    [InlineData(0, "seeker")]
    [InlineData(-1, "seeker")]
    [InlineData(42, "")]
    [InlineData(42, " ")]
    public async Task InvalidInternalCommandDoesNotOpenTransaction(long id, string owner)
    {
        var store = new Store();
        await Assert.ThrowsAnyAsync<ArgumentException>(() => store.Handler().HandleAsync(new(id, owner)));
        Assert.Empty(store.Calls);
    }

    [Fact]
    public async Task PreCancelledCommandDoesNotOpenTransaction()
    {
        var store = new Store();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.Handler().HandleAsync(new(42, "seeker"), new(true)));
        Assert.Empty(store.Calls);
    }

    [Fact]
    public async Task ScanUsesClockAndKeysetAndReturnsOnlyServerCandidateIdentities()
    {
        var store = new Store();
        var result = await new GetAutoCompletionCandidatesHandler(store, store).HandleAsync(new(10, 40));
        Assert.Equal(Due.AddHours(-72), store.Cutoff);
        Assert.Equal(10, store.BatchSize);
        Assert.Equal(40, store.AfterId);
        Assert.Equal(new AutoCompletionCandidateDto(42, "seeker"), Assert.Single(result.Value));
        Assert.Equal(new[] { "scan" }, store.Calls);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(501, 0)]
    [InlineData(50, -1)]
    public async Task InvalidInternalScanIsRejectedBeforeQuery(int size, long after)
    {
        var store = new Store();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => new GetAutoCompletionCandidatesHandler(store, store).HandleAsync(new(size, after)));
        Assert.Empty(store.Calls);
    }

    [Fact]
    public async Task RecurringShiftBefore72HoursAfterLastOccurrenceIsNotCompleted()
    {
        // Last occurrence: Wednesday 2026-11-04 22:00..02:00+07 -> ends 2026-11-05 02:00+07 (2026-11-04 19:00 UTC)
        // 72h later: 2026-11-07 19:00 UTC
        var store = new Store
        {
            Item = Store.CreateRecurringItem(),
            Now = new DateTime(2026, 11, 7, 18, 59, 59, DateTimeKind.Utc)
        };

        var completed = await store.Handler().HandleAsync(new(42, "seeker"));

        Assert.True(completed.IsSuccess);
        Assert.False(completed.Value);
        Assert.Equal(ApplicationStatus.Confirmed, store.Item.Status);
        AssertNoWrites(store);
    }

    [Fact]
    public async Task RecurringShiftAt72HoursAfterLastOccurrenceCompletesWithRecurringPayload()
    {
        // EndDate is Friday 2026-11-06, but DaysOfWeek only includes Mon(1) and Wed(3).
        // Last occurrence is Wed 2026-11-04 22:00 -> Thu 2026-11-05 02:00+07 = 2026-11-04 19:00 UTC.
        // 72h later: 2026-11-07 19:00 UTC.
        var store = new Store
        {
            Item = Store.CreateRecurringItem(),
            Now = new DateTime(2026, 11, 7, 19, 0, 0, DateTimeKind.Utc)
        };

        var completed = await store.Handler().HandleAsync(new(42, "seeker"));

        Assert.True(completed.IsSuccess);
        Assert.True(completed.Value);
        Assert.Equal(ApplicationStatus.Completed, store.Item.Status);
        Assert.Equal(1, store.Commits);
        Assert.Single(store.Notifications);
        Assert.Contains("Test job", store.Notifications[0].Content);
        Assert.Contains("Lịch làm việc định kỳ", store.Notifications[0].Content);
        Assert.DoesNotContain("''", store.Notifications[0].Content);
        Assert.Single(store.Outbox);
        using var payload = JsonDocument.Parse(store.Outbox[0].Payload);
        Assert.Equal(9, payload.RootElement.GetProperty("jobRecurringShiftId").GetInt64());
        Assert.True(payload.RootElement.GetProperty("jobTimeSlotId").ValueKind == JsonValueKind.Null);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public async Task ProjectDeadlineAutoCompletesAtExactSeventyTwoHourBoundary(int deltaTicks, bool expected)
    {
        var deadlineUtc = new DateTime(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc);
        var item = Store.CreateItem();
        item.JobTimeSlot = null;
        item.JobTimeSlotId = null;
        item.JobRecurringShift = null;
        item.JobRecurringShiftId = null;
        item.Job = new Job
        {
            Id = 5,
            Title = "Dự án thiết kế",
            JobType = JobType.ProjectDeadline,
            Deadline = deadlineUtc
        };
        var store = new Store { Item = item, Now = deadlineUtc.AddHours(72).AddTicks(deltaTicks) };

        var result = await store.Handler().HandleAsync(new(42, "seeker"));

        Assert.Equal(expected, result.Value);
        Assert.Equal(expected ? ApplicationStatus.Completed : ApplicationStatus.Confirmed, item.Status);
    }

    private static void AssertNoWrites(Store store)
    {
        Assert.Empty(store.Histories);
        Assert.Empty(store.Notifications);
        Assert.Empty(store.Outbox);
        Assert.Equal(0, store.Commits);
        Assert.DoesNotContain("update", store.Calls);
    }

    private sealed class Store : IApplicationRepository, IJobSeekerCvRepository, IUnitOfWork, IClock
    {
        public DateTime Now { get; set; } = Due;
        public DateTime UtcNow => Now;
        public JobSeeker? Owner { get; set; } = new() { Id = "seeker" };
        public JobApplication? Item { get; set; } = CreateItem();
        public Action? AfterOwnerLock { get; set; }
        public List<string> Calls { get; } = [];
        public List<ApplicationStatusHistory> Histories { get; } = [];
        public List<Notification> Notifications { get; } = [];
        public List<NotificationOutbox> Outbox { get; } = [];
        public int Commits { get; private set; }
        public int Rollbacks { get; private set; }
        public int DirectSaves { get; private set; }
        public string? FailAt { get; set; }
        public Exception Failure { get; } = new InvalidOperationException("injected failure");
        public bool RollbackFails { get; set; }
        public CancellationToken RollbackToken { get; private set; }
        public DateTime Cutoff { get; private set; }
        public int BatchSize { get; private set; }
        public long AfterId { get; private set; }
        public AutoCompleteOverdueApplicationsHandler Handler() => new(this, this, this, this);
        public Task BeginTransactionAsync(CancellationToken cancellationToken) { Calls.Add("begin"); return Task.CompletedTask; }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken) { DirectSaves++; return Task.FromResult(1); }
        public Task CommitTransactionAsync(CancellationToken cancellationToken)
        {
            Calls.Add("commit"); ThrowIf("commit"); Commits++; return Task.CompletedTask;
        }
        public Task RollbackTransactionAsync(CancellationToken cancellationToken)
        {
            Rollbacks++; RollbackToken = cancellationToken;
            if (RollbackFails) throw new InvalidOperationException("rollback failed");
            return Task.CompletedTask;
        }
        public Task<JobSeeker?> GetForUpdateAsync(string id, CancellationToken cancellationToken)
        {
            Calls.Add("owner"); Assert.Equal("seeker", id); AfterOwnerLock?.Invoke();
            cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult(Owner);
        }
        public Task<JobApplication?> GetMyApplicationForUpdateAsync(long id, string owner, CancellationToken cancellationToken)
        {
            Calls.Add("application"); Assert.Equal("owner", Calls[^2]);
            return Task.FromResult(Item is { } item && item.Id == id && item.JobSeekerId == owner ? item : null);
        }
        public Task UpdateAsync(JobApplication item, CancellationToken cancellationToken) { Calls.Add("update"); return Task.CompletedTask; }
        public Task AddStatusHistoryAsync(ApplicationStatusHistory history, CancellationToken cancellationToken)
        { Calls.Add("history"); ThrowIf("history"); Histories.Add(history); return Task.CompletedTask; }
        public Task AddNotificationWithOutboxAsync(Notification notice, NotificationOutbox outbox, CancellationToken cancellationToken)
        { Calls.Add("outbox"); ThrowIf("outbox"); Notifications.Add(notice); Outbox.Add(outbox); return Task.CompletedTask; }
        public Task<IReadOnlyList<JobApplication>> GetConfirmedApplicationsOverdueForCompletionAsync(DateTime cutoff, int size,
            CancellationToken cancellationToken, long afterApplicationId)
        {
            Calls.Add("scan"); Cutoff = cutoff; BatchSize = size; AfterId = afterApplicationId;
            return Task.FromResult<IReadOnlyList<JobApplication>>([Item!]);
        }
        private void ThrowIf(string point) { if (FailAt == point) throw Failure; }
        public static JobApplication CreateItem(ApplicationStatus state = ApplicationStatus.Confirmed)
        {
            var item = new JobApplication
            {
                Id = 42, JobSeekerId = "seeker", JobId = 10, JobTimeSlotId = 1, CvSnapshotUrl = "submitted-cv",
                Job = new Job { Id = 10, RecruiterId = "recruiter", Title = "Test job" },
                JobTimeSlot = new JobTimeSlot { Id = 1, WorkDate = new(2026, 11, 1), StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(15) }
            };
            item.MoveToTestStatus(state);
            item.ClearDomainEvents();
            return item;
        }
        public static JobApplication CreateRecurringItem(ApplicationStatus state = ApplicationStatus.Confirmed)
        {
            var item = new JobApplication
            {
                Id = 42, JobSeekerId = "seeker", JobId = 10, JobRecurringShiftId = 9, CvSnapshotUrl = "submitted-cv",
                Job = new Job { Id = 10, RecruiterId = "recruiter", Title = "Test job" },
                JobRecurringShift = new JobRecurringShift
                {
                    Id = 9,
                    JobId = 10,
                    DaysOfWeek = "[1,3]",
                    StartDate = new DateOnly(2026, 11, 2),
                    EndDate = new DateOnly(2026, 11, 6),
                    StartTime = TimeSpan.FromHours(22),
                    EndTime = TimeSpan.FromHours(2)
                }
            };
            item.MoveToTestStatus(state);
            item.ClearDomainEvents();
            return item;
        }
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
    }
}
