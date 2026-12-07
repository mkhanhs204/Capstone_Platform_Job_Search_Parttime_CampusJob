using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.SubmitCandidateReview;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Reviews.DTOs;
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

public class SubmitCandidateReviewHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobRepository _jobRepo = new();
    private readonly FakeApplicationRepository _appRepo = new();
    private readonly FakeReviewRepository _reviewRepo = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    private SubmitCandidateReviewHandler CreateHandler()
    {
        return new SubmitCandidateReviewHandler(
            _currentUser,
            _jobRepo,
            _appRepo,
            _reviewRepo,
            _unitOfWork);
    }

    private static Job CreateSampleJob(
        string recruiterId = "recruiter_test_1",
        long jobId = 100,
        string title = "Thiết kế banner sự kiện Online",
        JobType jobType = JobType.SpecificShift,
        bool isRemote = true)
    {
        return new Job
        {
            Id = jobId,
            RecruiterId = recruiterId,
            Title = title,
            JobType = jobType,
            IsRemote = isRemote,
            JobTimeSlots = new List<JobTimeSlot>(),
            JobCandidateCriteria = new List<JobCandidateCriterion>()
        };
    }

    private static ApplicationEntity CreateApplication(
        long id = 1,
        long jobId = 100,
        long timeSlotId = 10,
        string seekerId = "seeker_test_1",
        ApplicationStatus status = ApplicationStatus.Completed,
        Review? review = null,
        DateTime? completedAtUtc = null)
    {
        var app = new ApplicationEntity
        {
            Id = id,
            JobId = jobId,
            JobTimeSlotId = timeSlotId,
            JobSeekerId = seekerId,
            Review = review,
            CompletedAtUtc = completedAtUtc ?? (status == ApplicationStatus.Completed ? DateTime.UtcNow.AddDays(-1) : null)
        };

        if (status != ApplicationStatus.Pending)
        {
            app.MoveToTestStatus(status);
        }

        return app;
    }

    [Theory]
    [InlineData(JobType.SpecificShift)]
    [InlineData(JobType.RecurringParttime)]
    public async Task HandleAsync_ThrowsReviewNotSupportedForOfflineShift_WhenOfflineShiftBasedJob(JobType jobType)
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100, "Phục vụ tại chỗ", jobType, isRemote: false);
        _appRepo.ApplicationWithShiftToReturn = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Completed);

        var handler = CreateHandler();
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SubmitCandidateReviewCommand(5, "Tốt", 100, 1)));

        Assert.Equal(ErrorCode.ReviewNotSupportedForOfflineShift.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_Succeeds_WhenOfflineProjectDeadlineJob()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100, "Chụp ảnh sự kiện nộp album", JobType.ProjectDeadline, isRemote: false);
        _appRepo.ApplicationWithShiftToReturn = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Completed);

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new SubmitCandidateReviewCommand(5, "Ảnh đẹp, đúng hạn", 100, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal(5, result.Value.Rating);
    }

    [Fact]
    public async Task HandleAsync_ThrowsReviewSubmissionWindowExpired_WhenCompletedMoreThan14DaysAgo()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100, "Thiết kế Online", JobType.ProjectDeadline, isRemote: true);
        _appRepo.ApplicationWithShiftToReturn = CreateApplication(
            1, 100, 10, "seeker_1", ApplicationStatus.Completed, completedAtUtc: DateTime.UtcNow.AddDays(-15));

        var handler = CreateHandler();
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SubmitCandidateReviewCommand(4, "Tốt", 100, 1)));

        Assert.Equal(ErrorCode.ReviewSubmissionWindowExpired.Code, ex.ErrorCode.Code);
    }

    // =========================================================================
    // 1. AUTHENTICATION & AUTHORIZATION TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ThrowsAuthenticationRequired_WhenUserNotAuthenticated()
    {
        _currentUser.IsAuthenticated = false;
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SubmitCandidateReviewCommand(5, "Rất tốt", 100, 1)));

        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_ThrowsAuthenticationRequired_WhenUserIdIsNullOrWhitespace(string? userId)
    {
        _currentUser.UserId = userId;
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SubmitCandidateReviewCommand(5, "Rất tốt", 100, 1)));

        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsJobNotFound_WhenJobDoesNotExist()
    {
        _jobRepo.JobToReturn = null;
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SubmitCandidateReviewCommand(5, "Rất tốt", 999, 1)));

        Assert.Equal(ErrorCode.JobNotFound.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsJobForbidden_WhenCurrentUserIsNotJobOwner()
    {
        _currentUser.UserId = "different_recruiter";
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SubmitCandidateReviewCommand(5, "Rất tốt", 100, 1)));

        Assert.Equal(ErrorCode.JobForbidden.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_Succeeds_WhenRecruiterIdMatchesWithDifferentCase()
    {
        _currentUser.UserId = "RECRUITER_TEST_1";
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Completed);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new SubmitCandidateReviewCommand(5, "Rất tốt", 100, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal(5, result.Value.Rating);
    }

    // =========================================================================
    // 2. RATING VALIDATION TESTS
    // =========================================================================

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-10)]
    public async Task HandleAsync_ThrowsReviewRatingInvalid_WhenRatingIsLessThan1(int invalidRating)
    {
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SubmitCandidateReviewCommand(invalidRating, "Nhận xét", 100, 1)));

        Assert.Equal(ErrorCode.ReviewRatingInvalid.Code, ex.ErrorCode.Code);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(10)]
    public async Task HandleAsync_ThrowsReviewRatingInvalid_WhenRatingIsGreaterThan5(int invalidRating)
    {
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SubmitCandidateReviewCommand(invalidRating, "Nhận xét", 100, 1)));

        Assert.Equal(ErrorCode.ReviewRatingInvalid.Code, ex.ErrorCode.Code);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task HandleAsync_Succeeds_WhenRatingIsBetween1And5(int validRating)
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Completed);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new SubmitCandidateReviewCommand(validRating, "Đạt yêu cầu", 100, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal(validRating, result.Value.Rating);
    }

    // =========================================================================
    // 3. COMMENT VALIDATION TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ThrowsReviewCommentTooLong_WhenCommentExceeds1000Characters()
    {
        var longComment = new string('A', 1001);
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SubmitCandidateReviewCommand(5, longComment, 100, 1)));

        Assert.Equal(ErrorCode.ReviewCommentTooLong.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_Succeeds_WhenCommentIsExactly1000Characters()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Completed);
        _appRepo.ApplicationWithShiftToReturn = app;

        var maxComment = new string('M', 1000);
        var handler = CreateHandler();
        var result = await handler.HandleAsync(new SubmitCandidateReviewCommand(5, maxComment, 100, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal(maxComment, result.Value.Comment);
        Assert.NotNull(_reviewRepo.AddedReview);
        Assert.Equal(maxComment, _reviewRepo.AddedReview.Comment);
    }

    [Fact]
    public async Task HandleAsync_TrimsComment_WhenCommentHasLeadingOrTrailingWhitespace()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Completed);
        _appRepo.ApplicationWithShiftToReturn = app;

        var untrimmedComment = "   Làm việc rất chăm chỉ   ";
        var handler = CreateHandler();
        var result = await handler.HandleAsync(new SubmitCandidateReviewCommand(5, untrimmedComment, 100, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal("Làm việc rất chăm chỉ", result.Value.Comment);
        Assert.NotNull(_reviewRepo.AddedReview);
        Assert.Equal("Làm việc rất chăm chỉ", _reviewRepo.AddedReview.Comment);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_SetsCommentToNull_WhenCommentIsNullOrWhitespace(string? emptyComment)
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Completed);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new SubmitCandidateReviewCommand(4, emptyComment, 100, 1));

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.Comment);
        Assert.NotNull(_reviewRepo.AddedReview);
        Assert.Null(_reviewRepo.AddedReview.Comment);
    }

    // =========================================================================
    // 4. APPLICATION & STATUS VALIDATION TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ThrowsApplicationNotFound_WhenApplicationDoesNotExist()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        _appRepo.ApplicationWithShiftToReturn = null;
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SubmitCandidateReviewCommand(5, "Tốt", 100, 999)));

        Assert.Equal(ErrorCode.ApplicationNotFound.Code, ex.ErrorCode.Code);
    }

    [Theory]
    [InlineData(ApplicationStatus.Pending)]
    [InlineData(ApplicationStatus.Offered)]
    [InlineData(ApplicationStatus.Declined)]
    [InlineData(ApplicationStatus.OfferExpired)]
    [InlineData(ApplicationStatus.CancelledConflict)]
    [InlineData(ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.Withdrawn)]
    [InlineData(ApplicationStatus.Confirmed)]
    [InlineData(ApplicationStatus.NoShow)]
    public async Task HandleAsync_ThrowsReviewRequiresCompletedApplication_WhenApplicationStatusIsNotCompleted(ApplicationStatus invalidStatus)
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var app = CreateApplication(1, 100, 10, "seeker_1", invalidStatus);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SubmitCandidateReviewCommand(5, "Tốt", 100, 1)));

        Assert.Equal(ErrorCode.ReviewRequiresCompletedApplication.Code, ex.ErrorCode.Code);
    }

    // =========================================================================
    // 5. REVIEW UNIQUENESS TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ThrowsReviewAlreadySubmitted_WhenApplicationAlreadyHasReviewNavigation()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var existingReview = new Review
        {
            Id = 55,
            ApplicationId = 1,
            Rating = 5,
            Comment = "Đã đánh giá trước đó"
        };
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Completed, existingReview);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SubmitCandidateReviewCommand(5, "Đánh giá lại", 100, 1)));

        Assert.Equal(ErrorCode.ReviewAlreadySubmitted.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsReviewAlreadySubmitted_WhenReviewExistsInReviewRepository()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Completed, review: null);
        _appRepo.ApplicationWithShiftToReturn = app;
        _reviewRepo.ExistsToReturn = true;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SubmitCandidateReviewCommand(5, "Đánh giá lần hai", 100, 1)));

        Assert.Equal(ErrorCode.ReviewAlreadySubmitted.Code, ex.ErrorCode.Code);
    }

    // =========================================================================
    // 6. EXECUTION, TRANSACTION & SIDE EFFECTS TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_SuccessfullySubmitsReview_WhenAllConditionsMet()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100, "Phục vụ sự kiện cuối tuần");
        var app = CreateApplication(1, 100, 10, "seeker_123", ApplicationStatus.Completed, review: null);
        _appRepo.ApplicationWithShiftToReturn = app;
        _reviewRepo.ExistsToReturn = false;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new SubmitCandidateReviewCommand(5, "Sinh viên rất nhiệt tình!", 100, 1));

        Assert.True(result.IsSuccess);
        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.Equal(1, _unitOfWork.SaveChangesCallCount);
        Assert.True(_unitOfWork.CommitTransactionCalled);
        Assert.False(_unitOfWork.RollbackTransactionCalled);

        // Review assertions
        Assert.NotNull(_reviewRepo.AddedReview);
        Assert.Equal(1, _reviewRepo.AddedReview.ApplicationId);
        Assert.Equal("recruiter_test_1", _reviewRepo.AddedReview.RecruiterId);
        Assert.Equal("seeker_123", _reviewRepo.AddedReview.JobSeekerId);
        Assert.Equal((sbyte)5, _reviewRepo.AddedReview.Rating);
        Assert.Equal("Sinh viên rất nhiệt tình!", _reviewRepo.AddedReview.Comment);
        Assert.False(_reviewRepo.AddedReview.IsHidden);
        Assert.True(_reviewRepo.AddedReview.CreatedAtUtc > DateTime.MinValue);

        // In-app notification assertions
        Assert.NotNull(_appRepo.AddedNotification);
        Assert.Equal("seeker_123", _appRepo.AddedNotification.UserId);
        Assert.Equal("CANDIDATE_REVIEW_RECEIVED", _appRepo.AddedNotification.NotificationType);
        Assert.Equal("Bạn nhận được đánh giá mới từ Nhà tuyển dụng!", _appRepo.AddedNotification.Title);
        Assert.Contains("5/5", _appRepo.AddedNotification.Content);
        Assert.Contains("Phục vụ sự kiện cuối tuần", _appRepo.AddedNotification.Content);
        Assert.False(_appRepo.AddedNotification.IsRead);

        // Notification outbox assertions
        Assert.NotNull(_appRepo.AddedOutbox);
        Assert.Equal("REVIEW_CREATED:1", _appRepo.AddedOutbox.EventKey);
        Assert.Equal("CANDIDATE_REVIEW_RECEIVED", _appRepo.AddedOutbox.EventType);
        Assert.Equal("seeker_123", _appRepo.AddedOutbox.RecipientUserId);
        Assert.Equal(1, _appRepo.AddedOutbox.ApplicationId);
        Assert.Equal(NotificationOutboxDeliveryStatus.Pending, _appRepo.AddedOutbox.DeliveryStatus);

        using var payloadDoc = JsonDocument.Parse(_appRepo.AddedOutbox.Payload);
        var root = payloadDoc.RootElement;
        Assert.Equal(777, root.GetProperty("reviewId").GetInt64());
        Assert.Equal(1, root.GetProperty("applicationId").GetInt64());
        Assert.Equal(100, root.GetProperty("jobId").GetInt64());
        Assert.Equal(5, root.GetProperty("rating").GetInt32());

        // Result DTO assertions
        var dto = result.Value;
        Assert.NotNull(dto);
        Assert.Equal(777, dto.ReviewId);
        Assert.Equal(5, dto.Rating);
        Assert.Equal("Sinh viên rất nhiệt tình!", dto.Comment);
        Assert.True(dto.CreatedAtUtc > DateTime.MinValue);
    }

    // =========================================================================
    // 7. TRANSACTION ROLLBACK ON FAILURE TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_RollsBackTransactionAndRethrows_WhenAddReviewFails()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Completed);
        _appRepo.ApplicationWithShiftToReturn = app;
        _reviewRepo.ThrowOnAdd = true;

        var handler = CreateHandler();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new SubmitCandidateReviewCommand(5, "Tốt", 100, 1)));

        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.RollbackTransactionCalled);
        Assert.False(_unitOfWork.CommitTransactionCalled);
    }

    [Fact]
    public async Task HandleAsync_RollsBackTransactionAndRethrows_WhenSaveChangesAsyncFails()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Completed);
        _appRepo.ApplicationWithShiftToReturn = app;
        _unitOfWork.ThrowOnSaveChanges = true;

        var handler = CreateHandler();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new SubmitCandidateReviewCommand(5, "Tốt", 100, 1)));

        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.RollbackTransactionCalled);
        Assert.False(_unitOfWork.CommitTransactionCalled);
    }

    [Fact]
    public async Task HandleAsync_RollsBackTransactionAndRethrows_WhenAddNotificationWithOutboxFails()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Completed);
        _appRepo.ApplicationWithShiftToReturn = app;
        _appRepo.ThrowOnAddNotification = true;

        var handler = CreateHandler();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new SubmitCandidateReviewCommand(5, "Tốt", 100, 1)));

        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.RollbackTransactionCalled);
        Assert.False(_unitOfWork.CommitTransactionCalled);
    }

    [Fact]
    public async Task HandleAsync_RollsBackTransactionAndRethrows_WhenCommitTransactionFails()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Completed);
        _appRepo.ApplicationWithShiftToReturn = app;
        _unitOfWork.ThrowOnCommit = true;

        var handler = CreateHandler();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new SubmitCandidateReviewCommand(5, "Tốt", 100, 1)));

        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.RollbackTransactionCalled);
    }

    // =========================================================================
    // 8. CANCELLATION TOKEN PROPAGATION TEST
    // =========================================================================

    [Fact]
    public async Task HandleAsync_PropagatesCancellationToken_ToAllAsyncOperations()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Completed);
        _appRepo.ApplicationWithShiftToReturn = app;
        _reviewRepo.ExistsToReturn = false;

        using var cts = new CancellationTokenSource();
        var token = cts.Token;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new SubmitCandidateReviewCommand(5, "Tốt", 100, 1), token);

        Assert.True(result.IsSuccess);
        Assert.Equal(100, _jobRepo.CapturedJobId);
        Assert.Equal(token, _jobRepo.CapturedCancellationToken);
        Assert.Equal(100, _appRepo.CapturedJobId);
        Assert.Equal(1, _appRepo.CapturedApplicationId);
        Assert.Equal(token, _appRepo.CapturedCancellationToken);
        Assert.Equal(1, _reviewRepo.CapturedApplicationId);
        Assert.Equal(token, _reviewRepo.CapturedCancellationToken);
        Assert.Equal(token, _unitOfWork.CapturedCancellationToken);
    }

    // =========================================================================
    // FAKE TEST DOUBLES
    // =========================================================================

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "recruiter_test_1";
        public string? Email { get; set; } = "recruiter@campusjob.test";
        public string? Role { get; set; } = "Recruiter";
        public bool IsAuthenticated { get; set; } = true;
    }

    private sealed class FakeJobRepository : IJobRepository
    {
        public Job? JobToReturn { get; set; }
        public long CapturedJobId { get; private set; }
        public CancellationToken CapturedCancellationToken { get; private set; }

        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
        {
            CapturedJobId = id;
            CapturedCancellationToken = cancellationToken;
            return Task.FromResult(JobToReturn);
        }

        public Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult(JobToReturn);
        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> CategoryExistsAsync(int categoryId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<IReadOnlyList<Job>> GetOverdueOpenJobsAsync(DateTime nowUtc, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());

        public Task<(IReadOnlyList<Job> Items, int TotalCount)> GetRecruiterJobsPagedAsync(
            string recruiterId,
            string? keyword,
            JobStatus? status,
            bool? isHidden,
            JobAiModerationStatus? aiModerationStatus,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<(IReadOnlyList<Job> Items, int TotalCount)>((new List<Job>(), 0));
        }
    }

    private sealed class FakeApplicationRepository : IApplicationRepository
    {
        public ApplicationEntity? ApplicationWithShiftToReturn { get; set; }
        public ApplicationEntity? UpdatedApplication { get; private set; }
        public ApplicationStatusHistory? AddedStatusHistory { get; private set; }
        public Notification? AddedNotification { get; private set; }
        public NotificationOutbox? AddedOutbox { get; private set; }

        public bool ThrowOnUpdate { get; set; }
        public bool ThrowOnAddHistory { get; set; }
        public bool ThrowOnAddNotification { get; set; }

        public long CapturedJobId { get; private set; }
        public long CapturedApplicationId { get; private set; }
        public CancellationToken CapturedCancellationToken { get; private set; }

        public Task<ApplicationEntity?> GetApplicationWithShiftAsync(long jobId, long applicationId, CancellationToken cancellationToken = default)
        {
            CapturedJobId = jobId;
            CapturedApplicationId = applicationId;
            CapturedCancellationToken = cancellationToken;
            return Task.FromResult(ApplicationWithShiftToReturn);
        }

        public Task UpdateAsync(ApplicationEntity application, CancellationToken cancellationToken = default)
        {
            CapturedCancellationToken = cancellationToken;
            if (ThrowOnUpdate) throw new InvalidOperationException("Update failed");
            UpdatedApplication = application;
            return Task.CompletedTask;
        }

        public Task AddStatusHistoryAsync(ApplicationStatusHistory history, CancellationToken cancellationToken = default)
        {
            CapturedCancellationToken = cancellationToken;
            if (ThrowOnAddHistory) throw new InvalidOperationException("Add history failed");
            AddedStatusHistory = history;
            return Task.CompletedTask;
        }

        public Task AddNotificationWithOutboxAsync(Notification notification, NotificationOutbox outbox, CancellationToken cancellationToken = default)
        {
            CapturedCancellationToken = cancellationToken;
            if (ThrowOnAddNotification) throw new InvalidOperationException("Add notification failed");
            AddedNotification = notification;
            AddedOutbox = outbox;
            return Task.CompletedTask;
        }

        public Task<ApplicationEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult<ApplicationEntity?>(null);
        public Task<IReadOnlyList<ApplicationEntity>> GetBySeekerIdAsync(string seekerId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ApplicationEntity>>(new List<ApplicationEntity>());
        public Task<IReadOnlyList<ApplicationEntity>> GetByTimeSlotIdAsync(long timeSlotId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ApplicationEntity>>(new List<ApplicationEntity>());
        public Task AddAsync(ApplicationEntity application, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> HasAlreadyAppliedAsync(string seekerId, long timeSlotId, CancellationToken cancellationToken = default) => Task.FromResult(false);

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
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<(IReadOnlyList<ApplicationEntity> Items, int TotalCount)>((new List<ApplicationEntity>(), 0));
        }

        public Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(
            IReadOnlyCollection<string> jobSeekerIds,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>>(
                new Dictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>());
        }

        public Task<ApplicationEntity?> GetCandidateApplicationDetailAsync(
            long jobId,
            long applicationId,
            CancellationToken cancellationToken = default) => Task.FromResult<ApplicationEntity?>(null);
    }

    private sealed class FakeReviewRepository : IReviewRepository
    {
        public bool ExistsToReturn { get; set; }
        public Review? AddedReview { get; private set; }
        public bool ThrowOnAdd { get; set; }
        public long CapturedApplicationId { get; private set; }
        public CancellationToken CapturedCancellationToken { get; private set; }

        public Task<bool> ExistsByApplicationIdAsync(long applicationId, CancellationToken cancellationToken = default)
        {
            CapturedApplicationId = applicationId;
            CapturedCancellationToken = cancellationToken;
            return Task.FromResult(ExistsToReturn);
        }

        public Task AddAsync(Review review, CancellationToken cancellationToken = default)
        {
            CapturedCancellationToken = cancellationToken;
            if (ThrowOnAdd) throw new InvalidOperationException("Add review failed");
            if (review.Id == 0)
            {
                review.Id = 777;
            }
            AddedReview = review;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ReviewDto>> GetReviewsAsync(
            long? afterId,
            int take,
            int? rating,
            bool? isHidden,
            string? recruiterId,
            string? jobSeekerId,
            long? jobId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<ReviewDto>>(new List<ReviewDto>());
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public bool BeginTransactionCalled { get; private set; }
        public bool CommitTransactionCalled { get; private set; }
        public bool RollbackTransactionCalled { get; private set; }
        public int SaveChangesCallCount { get; private set; }
        public CancellationToken CapturedCancellationToken { get; private set; }

        public bool ThrowOnBegin { get; set; }
        public bool ThrowOnCommit { get; set; }
        public bool ThrowOnSaveChanges { get; set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            CapturedCancellationToken = cancellationToken;
            if (ThrowOnSaveChanges) throw new InvalidOperationException("SaveChanges failed");
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default)
        {
            CapturedCancellationToken = cancellationToken;
            if (ThrowOnBegin) throw new InvalidOperationException("Begin failed");
            BeginTransactionCalled = true;
            return Task.CompletedTask;
        }

        public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        {
            CapturedCancellationToken = cancellationToken;
            if (ThrowOnCommit) throw new InvalidOperationException("Commit failed");
            CommitTransactionCalled = true;
            return Task.CompletedTask;
        }

        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        {
            CapturedCancellationToken = cancellationToken;
            RollbackTransactionCalled = true;
            return Task.CompletedTask;
        }
    }
}
