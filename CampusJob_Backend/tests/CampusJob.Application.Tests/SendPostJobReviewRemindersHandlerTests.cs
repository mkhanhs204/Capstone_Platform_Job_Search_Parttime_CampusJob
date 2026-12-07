using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Jobs.Commands.SendPostJobReviewReminders;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

#pragma warning disable CS8601, CS8625
public class SendPostJobReviewRemindersHandlerTests
{
    private readonly FakeApplicationRepository _appRepo = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    private SendPostJobReviewRemindersHandler CreateHandler()
    {
        return new SendPostJobReviewRemindersHandler(_appRepo, _unitOfWork);
    }

    private static ApplicationEntity CreateCompletedApplication(
        long id = 1,
        long jobId = 100,
        long shiftId = 10,
        string seekerId = "seeker_1",
        string? recruiterId = "recruiter_test_1",
        string? jobTitle = "Trực fanpage Online",
        string? candidateFullName = "Nguyễn Văn A",
        string? candidateUsername = "nguyenvana",
        JobType jobType = JobType.SpecificShift,
        bool isRemote = true,
        DateTime? completedAtUtc = null)
    {
        Job? job = null;
        if (recruiterId != null || jobTitle != null)
        {
            job = new Job
            {
                Id = jobId,
                RecruiterId = recruiterId ?? string.Empty,
                Title = jobTitle ?? string.Empty,
                JobType = jobType,
                IsRemote = isRemote
            };
        }

        JobSeeker? seeker = null;
        if (candidateFullName != null || candidateUsername != null)
        {
            seeker = new JobSeeker
            {
                Id = seekerId,
                User = new User
                {
                    FullName = candidateFullName,
                    Username = candidateUsername ?? string.Empty
                }
            };
        }

        var app = new ApplicationEntity
        {
            Id = id,
            JobId = jobId,
            JobTimeSlotId = shiftId,
            JobSeekerId = seekerId,
            Job = job,
            JobSeeker = seeker,
            CompletedAtUtc = completedAtUtc ?? DateTime.UtcNow.AddHours(-2)
        };
        app.MoveToTestStatus(ApplicationStatus.Completed);
        return app;
    }

    [Fact]
    public async Task HandleAsync_SkipsOfflineShiftAndExpiredWindowApplications()
    {
        var offlineShift = CreateCompletedApplication(1, 100, 10, "seeker_1", "recruiter_1", "Phục vụ quán cafe", jobType: JobType.SpecificShift, isRemote: false);
        var expiredOnline = CreateCompletedApplication(2, 101, 11, "seeker_2", "recruiter_1", "Thiết kế Online", jobType: JobType.ProjectDeadline, isRemote: true, completedAtUtc: DateTime.UtcNow.AddDays(-15));
        var eligibleProject = CreateCompletedApplication(3, 102, 12, "seeker_3", "recruiter_1", "Chụp ảnh sự kiện", jobType: JobType.ProjectDeadline, isRemote: false);
        _appRepo.ApplicationsToReturn = new List<ApplicationEntity> { offlineShift, expiredOnline, eligibleProject };

        var handler = CreateHandler();
        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);
        Assert.Single(_appRepo.AddedNotificationsWithOutbox);
        Assert.Equal("REVIEW_REMINDER:3", _appRepo.AddedNotificationsWithOutbox[0].Outbox.EventKey);
    }

    // =========================================================================
    // 1. EMPTY LIST (NO-OP) TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ReturnsSuccessWithZero_AndDoesNotSaveChanges_WhenNoPendingApplicationsFound()
    {
        _appRepo.ApplicationsToReturn = new List<ApplicationEntity>();
        var handler = CreateHandler();

        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);
        Assert.Equal(0, _unitOfWork.SaveChangesCallCount);
        Assert.Empty(_appRepo.AddedNotificationsWithOutbox);
    }

    // =========================================================================
    // 2. SUCCESSFUL REMINDER CREATION TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_SendsRemindersAndSavesChanges_WhenCompletedApplicationsExist()
    {
        var app1 = CreateCompletedApplication(1, 100, 10, "seeker_1", "recruiter_1", "Phục vụ quán cà phê", "Nguyễn Văn A");
        var app2 = CreateCompletedApplication(2, 200, 20, "seeker_2", "recruiter_2", "Pha chế trà sữa", "Trần Thị B");
        _appRepo.ApplicationsToReturn = new List<ApplicationEntity> { app1, app2 };

        var handler = CreateHandler();
        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value);
        Assert.Equal(1, _unitOfWork.SaveChangesCallCount);
        Assert.Equal(2, _appRepo.AddedNotificationsWithOutbox.Count);

        // Verify first notification & outbox
        var (notif1, outbox1) = _appRepo.AddedNotificationsWithOutbox[0];
        Assert.Equal("recruiter_1", notif1.UserId);
        Assert.Equal("POST_JOB_REVIEW_REMINDER", notif1.NotificationType);
        Assert.Equal("Nhắc nhở đánh giá ứng viên sau khi hoàn thành", notif1.Title);
        Assert.Contains("Nguyễn Văn A", notif1.Content);
        Assert.Contains("Phục vụ quán cà phê", notif1.Content);
        Assert.False(notif1.IsRead);
        Assert.True(notif1.CreatedAtUtc > DateTime.MinValue);

        Assert.Equal("REVIEW_REMINDER:1", outbox1.EventKey);
        Assert.Equal("POST_JOB_REVIEW_REMINDER", outbox1.EventType);
        Assert.Equal("recruiter_1", outbox1.RecipientUserId);
        Assert.Equal(1, outbox1.ApplicationId);
        Assert.Equal(NotificationOutboxDeliveryStatus.Pending, outbox1.DeliveryStatus);
        Assert.True(outbox1.CreatedAtUtc > DateTime.MinValue);

        using var payloadDoc1 = JsonDocument.Parse(outbox1.Payload);
        var root1 = payloadDoc1.RootElement;
        Assert.Equal(1, root1.GetProperty("applicationId").GetInt64());
        Assert.Equal(100, root1.GetProperty("jobId").GetInt64());
        Assert.Equal(10, root1.GetProperty("jobTimeSlotId").GetInt64());
        Assert.Equal("seeker_1", root1.GetProperty("jobSeekerId").GetString());

        // Verify second notification & outbox
        var (notif2, outbox2) = _appRepo.AddedNotificationsWithOutbox[1];
        Assert.Equal("recruiter_2", notif2.UserId);
        Assert.Equal("REVIEW_REMINDER:2", outbox2.EventKey);
    }

    // =========================================================================
    // 3. CANDIDATE NAME FALLBACK RESOLUTION TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_UsesUserFullName_WhenFullNameIsPresent()
    {
        var app = CreateCompletedApplication(1, 100, 10, "seeker_1", "recruiter_1", "Phục vụ sự kiện", candidateFullName: "Lê Hoàng Nam", candidateUsername: "namlh");
        _appRepo.ApplicationsToReturn = new List<ApplicationEntity> { app };

        var handler = CreateHandler();
        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        var (notif, _) = _appRepo.AddedNotificationsWithOutbox[0];
        Assert.Contains("Lê Hoàng Nam", notif.Content);
    }

    [Fact]
    public async Task HandleAsync_FallsBackToUsername_WhenFullNameIsNull()
    {
        var app = CreateCompletedApplication(1, 100, 10, "seeker_1", "recruiter_1", "Phục vụ sự kiện", candidateFullName: null, candidateUsername: "namlh_dev");
        _appRepo.ApplicationsToReturn = new List<ApplicationEntity> { app };

        var handler = CreateHandler();
        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        var (notif, _) = _appRepo.AddedNotificationsWithOutbox[0];
        Assert.Contains("namlh_dev", notif.Content);
    }

    [Fact]
    public async Task HandleAsync_FallsBackToJobSeekerId_WhenJobSeekerOrUserIsNull()
    {
        var app = new ApplicationEntity
        {
            Id = 1,
            JobId = 100,
            JobTimeSlotId = 10,
            JobSeekerId = "seeker_uuid_999",
            Job = new Job { Id = 100, RecruiterId = "recruiter_1", Title = "Trực quầy vé", IsRemote = true },
            JobSeeker = null // JobSeeker navigation is null
        };
        app.MoveToTestStatus(ApplicationStatus.Completed);
        _appRepo.ApplicationsToReturn = new List<ApplicationEntity> { app };

        var handler = CreateHandler();
        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        var (notif, _) = _appRepo.AddedNotificationsWithOutbox[0];
        Assert.Contains("seeker_uuid_999", notif.Content);
    }

    [Fact]
    public async Task HandleAsync_FallsBackToJobSeekerId_WhenUserIsNullOnJobSeeker()
    {
        var app = new ApplicationEntity
        {
            Id = 1,
            JobId = 100,
            JobTimeSlotId = 10,
            JobSeekerId = "seeker_fallback_id",
            Job = new Job { Id = 100, RecruiterId = "recruiter_1", Title = "Phát tờ rơi", IsRemote = true },
            JobSeeker = new JobSeeker
            {
                Id = "seeker_fallback_id",
                User = null! // User navigation is null
            }
        };
        app.MoveToTestStatus(ApplicationStatus.Completed);
        _appRepo.ApplicationsToReturn = new List<ApplicationEntity> { app };

        var handler = CreateHandler();
        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        var (notif, _) = _appRepo.AddedNotificationsWithOutbox[0];
        Assert.Contains("seeker_fallback_id", notif.Content);
    }

    // =========================================================================
    // 4. JOB TITLE FALLBACK RESOLUTION TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_UsesJobTitle_WhenJobAndTitleArePresent()
    {
        var app = CreateCompletedApplication(1, 100, 10, "seeker_1", "recruiter_1", jobTitle: "Chăm sóc khách hàng");
        _appRepo.ApplicationsToReturn = new List<ApplicationEntity> { app };

        var handler = CreateHandler();
        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        var (notif, _) = _appRepo.AddedNotificationsWithOutbox[0];
        Assert.Contains("Chăm sóc khách hàng", notif.Content);
    }

    [Fact]
    public async Task HandleAsync_FallsBackToJobFormattedId_WhenJobTitleIsNull()
    {
        var app = new ApplicationEntity
        {
            Id = 5,
            JobId = 250,
            JobTimeSlotId = 10,
            JobSeekerId = "seeker_1",
            Job = new Job { Id = 250, RecruiterId = "recruiter_1", Title = null!, IsRemote = true },
            JobSeeker = new JobSeeker { Id = "seeker_1", User = new User { FullName = "Huy" } }
        };
        app.MoveToTestStatus(ApplicationStatus.Completed);
        _appRepo.ApplicationsToReturn = new List<ApplicationEntity> { app };

        var handler = CreateHandler();
        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        var (notif, _) = _appRepo.AddedNotificationsWithOutbox[0];
        Assert.Contains("Job #250", notif.Content);
    }

    // =========================================================================
    // 5. RECRUITER ID VALIDATION & SKIP (CONTINUE) TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_SkipsApplication_WhenJobIsNull()
    {
        var appWithoutJob = new ApplicationEntity
        {
            Id = 1,
            JobId = 100,
            JobTimeSlotId = 10,
            JobSeekerId = "seeker_1",
            Job = null
        };
        appWithoutJob.MoveToTestStatus(ApplicationStatus.Completed);

        var validApp = CreateCompletedApplication(2, 200, 20, "seeker_2", "recruiter_2", "Phục vụ quán ăn", "Thành");
        _appRepo.ApplicationsToReturn = new List<ApplicationEntity> { appWithoutJob, validApp };

        var handler = CreateHandler();
        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);
        Assert.Equal(1, _unitOfWork.SaveChangesCallCount);
        Assert.Single(_appRepo.AddedNotificationsWithOutbox);
        Assert.Equal("recruiter_2", _appRepo.AddedNotificationsWithOutbox[0].Notification.UserId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_SkipsApplication_WhenRecruiterIdIsNullOrWhitespace(string? invalidRecruiterId)
    {
        var appWithInvalidRecruiter = new ApplicationEntity
        {
            Id = 1,
            JobId = 100,
            JobTimeSlotId = 10,
            JobSeekerId = "seeker_1",
            Job = new Job { Id = 100, RecruiterId = invalidRecruiterId!, Title = "Việc làm" }
        };
        appWithInvalidRecruiter.MoveToTestStatus(ApplicationStatus.Completed);

        var validApp = CreateCompletedApplication(2, 200, 20, "seeker_2", "recruiter_valid", "Việc làm chuẩn", "Tuấn");
        _appRepo.ApplicationsToReturn = new List<ApplicationEntity> { appWithInvalidRecruiter, validApp };

        var handler = CreateHandler();
        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);
        Assert.Equal(1, _unitOfWork.SaveChangesCallCount);
        Assert.Single(_appRepo.AddedNotificationsWithOutbox);
        Assert.Equal("recruiter_valid", _appRepo.AddedNotificationsWithOutbox[0].Notification.UserId);
    }

    [Fact]
    public async Task HandleAsync_DoesNotCallSaveChanges_WhenAllApplicationsAreSkipped()
    {
        var app1 = new ApplicationEntity
        {
            Id = 1,
            JobId = 100,
            JobTimeSlotId = 10,
            JobSeekerId = "seeker_1",
            Job = null
        };
        app1.MoveToTestStatus(ApplicationStatus.Completed);

        var app2 = new ApplicationEntity
        {
            Id = 2,
            JobId = 200,
            JobTimeSlotId = 20,
            JobSeekerId = "seeker_2",
            Job = new Job { Id = 200, RecruiterId = "   ", Title = "Việc làm" }
        };
        app2.MoveToTestStatus(ApplicationStatus.Completed);

        _appRepo.ApplicationsToReturn = new List<ApplicationEntity> { app1, app2 };

        var handler = CreateHandler();
        var result = await handler.HandleAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);
        Assert.Equal(0, _unitOfWork.SaveChangesCallCount);
        Assert.Empty(_appRepo.AddedNotificationsWithOutbox);
    }

    // =========================================================================
    // 6. ERROR PROPAGATION TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_RethrowsException_WhenGetPendingApplicationsFails()
    {
        _appRepo.ThrowOnGetPending = true;
        var handler = CreateHandler();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync());

        Assert.Equal(0, _unitOfWork.SaveChangesCallCount);
        Assert.Empty(_appRepo.AddedNotificationsWithOutbox);
    }

    [Fact]
    public async Task HandleAsync_RethrowsException_WhenAddNotificationWithOutboxFails()
    {
        var app = CreateCompletedApplication(1, 100, 10, "seeker_1", "recruiter_1");
        _appRepo.ApplicationsToReturn = new List<ApplicationEntity> { app };
        _appRepo.ThrowOnAddNotificationWithOutbox = true;

        var handler = CreateHandler();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync());

        Assert.Equal(0, _unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task HandleAsync_RethrowsException_WhenSaveChangesFails()
    {
        var app = CreateCompletedApplication(1, 100, 10, "seeker_1", "recruiter_1");
        _appRepo.ApplicationsToReturn = new List<ApplicationEntity> { app };
        _unitOfWork.ThrowOnSaveChanges = true;

        var handler = CreateHandler();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync());

        Assert.Single(_appRepo.AddedNotificationsWithOutbox);
    }

    // =========================================================================
    // 7. CANCELLATION TOKEN PROPAGATION TEST
    // =========================================================================

    [Fact]
    public async Task HandleAsync_PropagatesCancellationToken_ToAllAsyncOperations()
    {
        var app = CreateCompletedApplication(1, 100, 10, "seeker_1", "recruiter_1");
        _appRepo.ApplicationsToReturn = new List<ApplicationEntity> { app };

        using var cts = new CancellationTokenSource();
        var token = cts.Token;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(token);

        Assert.True(result.IsSuccess);
        Assert.Equal(token, _appRepo.CapturedCancellationToken);
        Assert.Equal(token, _unitOfWork.CapturedCancellationToken);
        Assert.Equal(50, _appRepo.CapturedBatchSize);
        Assert.True(_appRepo.CapturedCompletedBeforeUtc > DateTime.MinValue);
    }

    // =========================================================================
    // FAKE TEST DOUBLES
    // =========================================================================

    private sealed class FakeApplicationRepository : IApplicationRepository
    {
        public IReadOnlyList<ApplicationEntity> ApplicationsToReturn { get; set; } = new List<ApplicationEntity>();
        public List<(Notification Notification, NotificationOutbox Outbox)> AddedNotificationsWithOutbox { get; } = new();

        public bool ThrowOnGetPending { get; set; }
        public bool ThrowOnAddNotificationWithOutbox { get; set; }

        public DateTime CapturedCompletedBeforeUtc { get; private set; }
        public int CapturedBatchSize { get; private set; }
        public CancellationToken CapturedCancellationToken { get; private set; }

        public Task<IReadOnlyList<ApplicationEntity>> GetCompletedApplicationsPendingReviewReminderAsync(
            DateTime completedBeforeUtc,
            int batchSize = 50,
            CancellationToken cancellationToken = default)
        {
            CapturedCompletedBeforeUtc = completedBeforeUtc;
            CapturedBatchSize = batchSize;
            CapturedCancellationToken = cancellationToken;

            if (ThrowOnGetPending)
                throw new InvalidOperationException("Failed to get pending review reminders.");

            return Task.FromResult(ApplicationsToReturn);
        }

        public Task AddNotificationWithOutboxAsync(
            Notification notification,
            NotificationOutbox outbox,
            CancellationToken cancellationToken = default)
        {
            CapturedCancellationToken = cancellationToken;

            if (ThrowOnAddNotificationWithOutbox)
                throw new InvalidOperationException("Failed to add notification with outbox.");

            AddedNotificationsWithOutbox.Add((notification, outbox));
            return Task.CompletedTask;
        }

        public Task<ApplicationEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult<ApplicationEntity?>(null);
        public Task<IReadOnlyList<ApplicationEntity>> GetBySeekerIdAsync(string seekerId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ApplicationEntity>>(new List<ApplicationEntity>());
        public Task<IReadOnlyList<ApplicationEntity>> GetByTimeSlotIdAsync(long timeSlotId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ApplicationEntity>>(new List<ApplicationEntity>());
        public Task AddAsync(ApplicationEntity application, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(ApplicationEntity application, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> HasAlreadyAppliedAsync(string seekerId, long timeSlotId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<(IReadOnlyList<ApplicationEntity> Items, int TotalCount)> GetJobCandidatesPagedAsync(long jobId, long? jobTimeSlotId, ApplicationStatus? status, string? keyword, IReadOnlyCollection<long>? matchedCriterionIds, bool matchAllCriteria, AiScreeningTaskStatus? aiScreeningStatus, int pageNumber, int pageSize, CancellationToken cancellationToken = default) => Task.FromResult<(IReadOnlyList<ApplicationEntity>, int)>((new List<ApplicationEntity>(), 0));
        public Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(IReadOnlyCollection<string> jobSeekerIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyDictionary<string, (double?, int, int, int)>>(new Dictionary<string, (double?, int, int, int)>());
        public Task<ApplicationEntity?> GetCandidateApplicationDetailAsync(long jobId, long applicationId, CancellationToken cancellationToken = default) => Task.FromResult<ApplicationEntity?>(null);
        public Task<ApplicationEntity?> GetApplicationWithShiftAsync(long jobId, long applicationId, CancellationToken cancellationToken = default) => Task.FromResult<ApplicationEntity?>(null);
        public Task AddStatusHistoryAsync(ApplicationStatusHistory history, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCallCount { get; private set; }
        public CancellationToken CapturedCancellationToken { get; private set; }
        public bool ThrowOnSaveChanges { get; set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            CapturedCancellationToken = cancellationToken;
            if (ThrowOnSaveChanges)
                throw new InvalidOperationException("Failed to save changes.");
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
