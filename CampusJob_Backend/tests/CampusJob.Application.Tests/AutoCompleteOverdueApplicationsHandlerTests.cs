using System.Text.Json;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Jobs.Commands.AutoCompleteOverdueApplications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class AutoCompleteOverdueApplicationsHandlerTests
{
    private readonly FakeAutoCompleteApplicationRepository _appRepo = new();
    private readonly FakeAutoCompleteUnitOfWork _unitOfWork = new();

    private AutoCompleteOverdueApplicationsHandler CreateHandler() =>
        new(_appRepo, _unitOfWork);

    private static ApplicationEntity CreateConfirmedApplication(
        long id = 1,
        long jobId = 100,
        long shiftId = 10,
        string seekerId = "seeker_1",
        string? jobTitle = "Phục vụ quán cà phê",
        double hoursSinceShiftEnded = 73)
    {
        // Tinh WorkDate va EndTime theo gio Viet Nam (UTC+7) de cach thoi diem hien tai hoursSinceShiftEnded gio
        var targetEndUtc = DateTime.UtcNow.AddHours(-hoursSinceShiftEnded);
        var vietnamEndLocal = targetEndUtc.AddHours(7);
        var workDate = DateOnly.FromDateTime(vietnamEndLocal);
        var endTime = new TimeSpan(vietnamEndLocal.Hour, vietnamEndLocal.Minute, 0);
        var startTime = endTime > TimeSpan.FromHours(1)
            ? endTime.Subtract(TimeSpan.FromHours(1))
            : TimeSpan.Zero;

        var shift = new JobTimeSlot
        {
            Id = shiftId,
            JobId = jobId,
            WorkDate = workDate,
            StartTime = startTime,
            EndTime = endTime,
            Vacancies = 2
        };

        var job = jobTitle is not null
            ? new Job
            {
                Id = jobId,
                RecruiterId = "recruiter_1",
                Title = jobTitle
            }
            : null;

        var app = new ApplicationEntity
        {
            Id = id,
            JobId = jobId,
            JobTimeSlotId = shiftId,
            JobSeekerId = seekerId,
            Job = job!,
            JobTimeSlot = shift
        };
        app.ChangeStatus(ApplicationStatus.Confirmed);
        return app;
    }

    [Fact]
    public async Task HandleAsync_ShouldReturnZero_WhenNoOverdueConfirmedApplicationsExist()
    {
        var handler = CreateHandler();

        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);
        Assert.Equal(0, _unitOfWork.BeginTransactionCount);
        Assert.Equal(0, _unitOfWork.CommitTransactionCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldTransitionToCompleted_RecordHistoryAndOutbox_WhenShiftEndedMoreThan72HoursAgo()
    {
        var app = CreateConfirmedApplication(id: 501, jobId: 200, shiftId: 30, seekerId: "seeker_99", jobTitle: "Pha chế ca sáng", hoursSinceShiftEnded: 73);
        _appRepo.SeededApplications.Add(app);

        var handler = CreateHandler();
        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);
        Assert.Equal(ApplicationStatus.Completed, app.Status);
        Assert.Equal("AUTO_COMPLETED_AFTER_72H", app.StatusReason);
        Assert.NotNull(app.CompletedAtUtc);

        Assert.Equal(1, _unitOfWork.BeginTransactionCount);
        Assert.Equal(1, _unitOfWork.SaveChangesCount);
        Assert.Equal(1, _unitOfWork.CommitTransactionCount);

        var history = Assert.Single(_appRepo.AddedHistories);
        Assert.Equal(501, history.ApplicationId);
        Assert.Null(history.ActorUserId);
        Assert.Equal("CONFIRMED", history.OldStatus);
        Assert.Equal("COMPLETED", history.NewStatus);
        Assert.Equal("AUTO_COMPLETED_AFTER_72H", history.ReasonCode);

        var (notif, outbox) = Assert.Single(_appRepo.AddedNotificationsWithOutbox);
        Assert.Equal("seeker_99", notif.UserId);
        Assert.Equal("SHIFT_COMPLETED", notif.NotificationType);
        Assert.Contains("Pha chế ca sáng", notif.Content);

        Assert.Equal("APP_STATUS:501:COMPLETED", outbox.EventKey);
        Assert.Equal("APPLICATION_COMPLETED", outbox.EventType);
        Assert.Equal("seeker_99", outbox.RecipientUserId);
        Assert.Equal(501, outbox.ApplicationId);

        using var doc = JsonDocument.Parse(outbox.Payload);
        Assert.True(doc.RootElement.GetProperty("autoCompleted").GetBoolean());
        Assert.Equal("COMPLETED", doc.RootElement.GetProperty("newStatus").GetString());
    }

    [Fact]
    public async Task HandleAsync_ShouldNotAutoComplete_WhenShiftEndedLessThan72HoursAgo()
    {
        var app = CreateConfirmedApplication(id: 502, hoursSinceShiftEnded: 70);
        _appRepo.SeededApplications.Add(app);

        var handler = CreateHandler();
        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);
        Assert.Equal(ApplicationStatus.Confirmed, app.Status);
        Assert.Null(app.CompletedAtUtc);
        Assert.Empty(_appRepo.AddedHistories);
        Assert.Empty(_appRepo.AddedNotificationsWithOutbox);
    }

    [Theory]
    [InlineData(ApplicationStatus.Pending)]
    [InlineData(ApplicationStatus.Offered)]
    [InlineData(ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.NoShow)]
    public async Task HandleAsync_ShouldIgnoreApplication_WhenStatusIsNotConfirmed(ApplicationStatus status)
    {
        var app = CreateConfirmedApplication(id: 503, hoursSinceShiftEnded: 80);
        app.ChangeStatus(status);
        _appRepo.SeededApplications.Add(app);

        var handler = CreateHandler();
        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);
        Assert.Equal(status, app.Status);
        Assert.Empty(_appRepo.AddedHistories);
    }

    [Fact]
    public async Task HandleAsync_ShouldRollbackTransactionAndRethrow_WhenRepositoryThrowsException()
    {
        var app = CreateConfirmedApplication(id: 504, hoursSinceShiftEnded: 75);
        _appRepo.SeededApplications.Add(app);
        _appRepo.ThrowOnUpdate = true;

        var handler = CreateHandler();

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.HandleAsync());
        Assert.Equal(1, _unitOfWork.BeginTransactionCount);
        Assert.Equal(1, _unitOfWork.RollbackTransactionCount);
        Assert.Equal(0, _unitOfWork.CommitTransactionCount);
    }

    private sealed class FakeAutoCompleteUnitOfWork : IUnitOfWork
    {
        public int BeginTransactionCount { get; private set; }
        public int CommitTransactionCount { get; private set; }
        public int RollbackTransactionCount { get; private set; }
        public int SaveChangesCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default)
        {
            BeginTransactionCount++;
            return Task.CompletedTask;
        }

        public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        {
            CommitTransactionCount++;
            return Task.CompletedTask;
        }

        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        {
            RollbackTransactionCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeAutoCompleteApplicationRepository : IApplicationRepository
    {
        public List<ApplicationEntity> SeededApplications { get; } = [];
        public List<ApplicationStatusHistory> AddedHistories { get; } = [];
        public List<(Notification Notification, NotificationOutbox Outbox)> AddedNotificationsWithOutbox { get; } = [];
        public bool ThrowOnUpdate { get; set; }

        public Task<IReadOnlyList<ApplicationEntity>> GetConfirmedApplicationsOverdueForCompletionAsync(
            DateTime shiftEndedBeforeUtc,
            int batchSize = 50,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<ApplicationEntity>>(SeededApplications.Take(batchSize).ToList());
        }

        public Task UpdateAsync(ApplicationEntity application, CancellationToken cancellationToken = default)
        {
            if (ThrowOnUpdate)
                throw new InvalidOperationException("Simulated DB update error.");

            return Task.CompletedTask;
        }

        public Task AddStatusHistoryAsync(ApplicationStatusHistory history, CancellationToken cancellationToken = default)
        {
            AddedHistories.Add(history);
            return Task.CompletedTask;
        }

        public Task AddNotificationWithOutboxAsync(Notification notification, NotificationOutbox outbox, CancellationToken cancellationToken = default)
        {
            AddedNotificationsWithOutbox.Add((notification, outbox));
            return Task.CompletedTask;
        }

        public Task<ApplicationEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<ApplicationEntity>> GetBySeekerIdAsync(string seekerId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<ApplicationEntity>> GetByTimeSlotIdAsync(long timeSlotId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddAsync(ApplicationEntity application, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> HasAlreadyAppliedAsync(string seekerId, long timeSlotId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<(IReadOnlyList<ApplicationEntity> Items, int TotalCount)> GetJobCandidatesPagedAsync(
            long jobId,
            long? jobTimeSlotId,
            ApplicationStatus? status,
            string? keyword,
            IReadOnlyCollection<long>? matchedCriterionIds,
            bool matchAllCriteria,
            AiScreeningTaskStatus? aiScreeningStatus,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(IReadOnlyCollection<string> jobSeekerIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ApplicationEntity?> GetCandidateApplicationDetailAsync(long jobId, long applicationId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
