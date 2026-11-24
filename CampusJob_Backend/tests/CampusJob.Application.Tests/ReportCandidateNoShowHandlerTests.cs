using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Jobs.Commands.ReportCandidateNoShow;
using CampusJob.Application.Features.Jobs.DTOs;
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

public class ReportCandidateNoShowHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobRepository _jobRepo = new();
    private readonly FakeApplicationRepository _appRepo = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    [Fact]
    public async Task HandleAsync_ReportsNoShowAndReleasesRecurringGroupCapacity()
    {
        var job = CreateSampleJob();
        job.JobType = JobType.RecurringParttime;
        _jobRepo.JobToReturn = job;
        var group = new JobRecurringShift
        {
            Id = 21, ShiftName = "Ca sáng", StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)),
            EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), DaysOfWeek = "[1,2,3,4,5,6,7]",
            StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12), Vacancies = 2
        };
        var application = CreateApplication();
        application.JobTimeSlotId = null;
        application.JobRecurringShiftId = group.Id;
        application.JobRecurringShift = group;
        group.Applications.Add(application);
        _appRepo.ApplicationWithShiftToReturn = application;

        var result = await CreateHandler().HandleAsync(new ReportCandidateNoShowCommand("Ứng viên vắng mặt", job.Id, application.Id));

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationStatus.NoShow, result.Value.CurrentStatus);
        Assert.Equal(group.Id, result.Value.JobRecurringShiftId);
        Assert.Equal(group.ShiftName, result.Value.RecurringShiftName);
        Assert.Equal(2, result.Value.ShiftAvailableVacancies);
        Assert.Equal("NO_SHOW", _appRepo.AddedStatusHistory!.NewStatus);
        Assert.NotNull(_appRepo.AddedNotification);
        Assert.Equal($"APP_STATUS:{application.Id}:NO_SHOW", _appRepo.AddedOutbox!.EventKey);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowNoShowReasonTooShort_WhenReasonLessThan5Chars()
    {
        var job = CreateSampleJob();
        _jobRepo.JobToReturn = job;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CreateHandler().HandleAsync(new ReportCandidateNoShowCommand("abc", job.Id, 1)));

        Assert.Equal(ErrorCode.NoShowReasonTooShort, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowOutcomeGracePeriodExpired_WhenShiftEndedOver72HoursAgo()
    {
        var job = CreateSampleJob();
        _jobRepo.JobToReturn = job;
        var shiftEndVn = VietnamTimeHelper.ToVietnamTime(DateTime.UtcNow.AddHours(-74));
        var shift = new JobTimeSlot
        {
            Id = 10,
            JobId = job.Id,
            WorkDate = DateOnly.FromDateTime(shiftEndVn.AddHours(-2)),
            StartTime = new TimeSpan(shiftEndVn.AddHours(-2).Hour, shiftEndVn.AddHours(-2).Minute, 0),
            EndTime = new TimeSpan(shiftEndVn.Hour, shiftEndVn.Minute, 0),
            Vacancies = 3
        };
        var application = CreateApplication();
        application.JobTimeSlot = shift;
        application.JobTimeSlotId = shift.Id;
        _appRepo.ApplicationWithShiftToReturn = application;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CreateHandler().HandleAsync(new ReportCandidateNoShowCommand("Ứng viên vắng mặt không báo trước", job.Id, application.Id)));

        Assert.Equal(ErrorCode.OutcomeGracePeriodExpired, ex.ErrorCode);
    }

    private ReportCandidateNoShowHandler CreateHandler()
    {
        return new ReportCandidateNoShowHandler(_currentUser, _jobRepo, _appRepo, _unitOfWork);
    }

    private static Job CreateSampleJob(string recruiterId = "recruiter_test_1", long jobId = 100, string title = "Phục vụ quán cà phê")
    {
        return new Job
        {
            Id = jobId,
            RecruiterId = recruiterId,
            Title = title,
            JobTimeSlots = new List<JobTimeSlot>(),
            JobCandidateCriteria = new List<JobCandidateCriterion>()
        };
    }

    private static JobTimeSlot CreateStartedShift(
        long shiftId = 10,
        long jobId = 100,
        int vacancies = 3,
        double hoursStartedAgo = 1)
    {
        var nowUtc = DateTime.UtcNow;
        var startUtc = nowUtc.AddHours(-hoursStartedAgo);
        var startVn = startUtc.AddHours(7);

        return new JobTimeSlot
        {
            Id = shiftId,
            JobId = jobId,
            WorkDate = DateOnly.FromDateTime(startVn),
            StartTime = new TimeSpan(startVn.Hour, startVn.Minute, startVn.Second),
            EndTime = new TimeSpan((startVn.Hour + 4) % 24, startVn.Minute, startVn.Second),
            Vacancies = vacancies,
            Applications = new List<ApplicationEntity>()
        };
    }

    private static JobTimeSlot CreateFutureShift(
        long shiftId = 10,
        long jobId = 100,
        int vacancies = 3,
        double hoursUntilStart = 2)
    {
        var nowUtc = DateTime.UtcNow;
        var startUtc = nowUtc.AddHours(hoursUntilStart);
        var startVn = startUtc.AddHours(7);

        return new JobTimeSlot
        {
            Id = shiftId,
            JobId = jobId,
            WorkDate = DateOnly.FromDateTime(startVn),
            StartTime = new TimeSpan(startVn.Hour, startVn.Minute, startVn.Second),
            EndTime = new TimeSpan((startVn.Hour + 4) % 24, startVn.Minute, startVn.Second),
            Vacancies = vacancies,
            Applications = new List<ApplicationEntity>()
        };
    }

    private static ApplicationEntity CreateApplication(
        long id = 1,
        long jobId = 100,
        long timeSlotId = 10,
        string seekerId = "seeker_test_1",
        ApplicationStatus status = ApplicationStatus.Confirmed,
        JobTimeSlot? shift = null)
    {
        var app = new ApplicationEntity
        {
            Id = id,
            JobId = jobId,
            JobTimeSlotId = timeSlotId,
            JobSeekerId = seekerId,
            JobTimeSlot = shift!
        };

        if (status != ApplicationStatus.Pending)
        {
            app.MoveToTestStatus(status);
        }

        if (shift != null && !shift.Applications.Contains(app))
        {
            shift.Applications.Add(app);
        }

        return app;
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
            handler.HandleAsync(new ReportCandidateNoShowCommand("Ứng viên không đến", 100, 1)));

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
            handler.HandleAsync(new ReportCandidateNoShowCommand("Ứng viên không đến", 100, 1)));

        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsJobNotFound_WhenJobDoesNotExist()
    {
        _jobRepo.JobToReturn = null;
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ReportCandidateNoShowCommand("Ứng viên không đến", 999, 1)));

        Assert.Equal(ErrorCode.JobNotFound.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsJobForbidden_WhenCurrentUserIsNotJobOwner()
    {
        _currentUser.UserId = "different_recruiter";
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ReportCandidateNoShowCommand("Ứng viên không đến", 100, 1)));

        Assert.Equal(ErrorCode.JobForbidden.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_Succeeds_WhenRecruiterIdMatchesWithDifferentCase()
    {
        _currentUser.UserId = "RECRUITER_TEST_1";
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);

        var shift = CreateStartedShift(10, 100, vacancies: 2, hoursStartedAgo: 1);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new ReportCandidateNoShowCommand("Ứng viên không đến", 100, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationStatus.NoShow, result.Value.CurrentStatus);
    }

    [Fact]
    public async Task HandleAsync_ProjectDeadline_ShouldThrowShiftNotStarted_WhenBeforeDeadline()
    {
        var job = CreateSampleJob();
        job.JobType = JobType.ProjectDeadline;
        job.Vacancies = 2;
        job.Deadline = DateTime.UtcNow.AddHours(6);
        _jobRepo.JobToReturn = job;

        var application = CreateApplication(shift: null);
        application.JobTimeSlotId = null;
        application.Job = job;
        job.Applications.Add(application);
        _appRepo.ApplicationWithShiftToReturn = application;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CreateHandler().HandleAsync(new ReportCandidateNoShowCommand("Quá hạn không bàn giao sản phẩm", job.Id, application.Id)));

        Assert.Equal(ErrorCode.ShiftNotStartedCannotMarkOutcome, ex.ErrorCode);
        Assert.Equal(ApplicationStatus.Confirmed, application.Status);
        Assert.False(_unitOfWork.BeginTransactionCalled);
    }

    [Fact]
    public async Task HandleAsync_ProjectDeadline_ShouldReportNoShowAndReleaseCapacity_WhenWithin72HoursAfterDeadline()
    {
        var job = CreateSampleJob();
        job.JobType = JobType.ProjectDeadline;
        job.Vacancies = 2;
        job.Deadline = DateTime.UtcNow.AddHours(-2);
        _jobRepo.JobToReturn = job;

        var application = CreateApplication(shift: null);
        application.JobTimeSlotId = null;
        application.Job = job;
        job.Applications.Add(application);
        _appRepo.ApplicationWithShiftToReturn = application;

        var result = await CreateHandler().HandleAsync(
            new ReportCandidateNoShowCommand("Quá hạn không bàn giao sản phẩm", job.Id, application.Id));

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationStatus.NoShow, result.Value.CurrentStatus);
        Assert.Equal(2, result.Value.ShiftAvailableVacancies);
        Assert.NotNull(_appRepo.AddedNotification);
        Assert.Equal("Ghi nhận không bàn giao dự án", _appRepo.AddedNotification!.Title);
        Assert.NotNull(_appRepo.AddedOutbox);
        Assert.Contains("ProjectDeadline", _appRepo.AddedOutbox!.Payload);
    }

    [Fact]
    public async Task HandleAsync_ProjectDeadline_ShouldThrowOutcomeGracePeriodExpired_WhenOver72HoursAfterDeadline()
    {
        var job = CreateSampleJob();
        job.JobType = JobType.ProjectDeadline;
        job.Vacancies = 2;
        job.Deadline = DateTime.UtcNow.AddHours(-74);
        _jobRepo.JobToReturn = job;

        var application = CreateApplication(shift: null);
        application.JobTimeSlotId = null;
        application.Job = job;
        job.Applications.Add(application);
        _appRepo.ApplicationWithShiftToReturn = application;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CreateHandler().HandleAsync(new ReportCandidateNoShowCommand("Quá hạn không bàn giao sản phẩm", job.Id, application.Id)));

        Assert.Equal(ErrorCode.OutcomeGracePeriodExpired, ex.ErrorCode);
        Assert.Equal(ApplicationStatus.Confirmed, application.Status);
        Assert.False(_unitOfWork.BeginTransactionCalled);
    }

    // =========================================================================
    // 2. REASON VALIDATION TESTS
    // =========================================================================

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_ThrowsNoShowReasonRequired_WhenReasonIsNullOrWhitespace(string? reason)
    {
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ReportCandidateNoShowCommand(reason!, 100, 1)));

        Assert.Equal(ErrorCode.NoShowReasonRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsNoShowReasonTooLong_WhenReasonExceeds500Characters()
    {
        var longReason = new string('X', 501);
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ReportCandidateNoShowCommand(longReason, 100, 1)));

        Assert.Equal(ErrorCode.NoShowReasonTooLong.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_Succeeds_WhenReasonIsExactly500Characters()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var shift = CreateStartedShift(10, 100, vacancies: 2, hoursStartedAgo: 1);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var maxReason = new string('A', 500);
        var handler = CreateHandler();
        var result = await handler.HandleAsync(new ReportCandidateNoShowCommand(maxReason, 100, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationStatus.NoShow, result.Value.CurrentStatus);
        Assert.NotNull(_appRepo.AddedStatusHistory);
        Assert.Equal(maxReason, _appRepo.AddedStatusHistory.Details);
    }

    [Fact]
    public async Task HandleAsync_TrimsReason_WhenReasonHasLeadingOrTrailingWhitespace()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var shift = CreateStartedShift(10, 100, vacancies: 2, hoursStartedAgo: 1);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var untrimmedReason = "   Ứng viên không có mặt tại ca làm việc   ";
        var handler = CreateHandler();
        var result = await handler.HandleAsync(new ReportCandidateNoShowCommand(untrimmedReason, 100, 1));

        Assert.True(result.IsSuccess);
        Assert.NotNull(_appRepo.AddedStatusHistory);
        Assert.Equal("Ứng viên không có mặt tại ca làm việc", _appRepo.AddedStatusHistory.Details);
    }

    // =========================================================================
    // 3. APPLICATION & SHIFT EXISTENCE & STATE TRANSITION TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ThrowsApplicationNotFound_WhenApplicationDoesNotExist()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        _appRepo.ApplicationWithShiftToReturn = null;
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ReportCandidateNoShowCommand("Ứng viên vắng mặt", 100, 999)));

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
    [InlineData(ApplicationStatus.Completed)]
    [InlineData(ApplicationStatus.NoShow)]
    public async Task HandleAsync_ThrowsApplicationInvalidStateTransition_WhenStatusIsNotConfirmed(ApplicationStatus invalidStatus)
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var shift = CreateStartedShift(10, 100, vacancies: 2, hoursStartedAgo: 1);
        var app = CreateApplication(1, 100, 10, "seeker_1", invalidStatus, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ReportCandidateNoShowCommand("Ứng viên vắng mặt", 100, 1)));

        Assert.Equal(ErrorCode.ApplicationInvalidStateTransition.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsJobShiftNotFound_WhenShiftIsNull()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift: null);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ReportCandidateNoShowCommand("Ứng viên vắng mặt", 100, 1)));

        Assert.Equal(ErrorCode.JobShiftNotFound.Code, ex.ErrorCode.Code);
    }

    // =========================================================================
    // 4. SHIFT TIMING VALIDATION TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ThrowsShiftNotStartedCannotMarkOutcome_WhenShiftHasNotStartedYet()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        // Shift starts in 2 hours -> nowUtc < shiftStartUtc
        var shift = CreateFutureShift(10, 100, vacancies: 2, hoursUntilStart: 2);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ReportCandidateNoShowCommand("Ứng viên chưa đến", 100, 1)));

        Assert.Equal(ErrorCode.ShiftNotStartedCannotMarkOutcome.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_Succeeds_WhenShiftHasAlreadyStarted()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        // Shift started 1 hour ago -> nowUtc >= shiftStartUtc
        var shift = CreateStartedShift(10, 100, vacancies: 2, hoursStartedAgo: 1);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new ReportCandidateNoShowCommand("Ứng viên không đến làm việc", 100, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationStatus.NoShow, result.Value.CurrentStatus);
    }

    // =========================================================================
    // 5. EXECUTION & TRANSACTION TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_SuccessfullyRecordsNoShow_WhenAllConditionsMet()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100, "Phục vụ sự kiện");
        var shift = CreateStartedShift(10, 100, vacancies: 5, hoursStartedAgo: 2);
        var app = CreateApplication(1, 100, 10, "seeker_123", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new ReportCandidateNoShowCommand("Không có mặt khi điểm danh", 100, 1));

        Assert.True(result.IsSuccess);
        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.CommitTransactionCalled);
        Assert.False(_unitOfWork.RollbackTransactionCalled);

        // Application assertions
        Assert.NotNull(_appRepo.UpdatedApplication);
        Assert.Equal(ApplicationStatus.NoShow, _appRepo.UpdatedApplication.Status);
        Assert.Equal("CANDIDATE_NO_SHOW", _appRepo.UpdatedApplication.StatusReason);
        Assert.True(_appRepo.UpdatedApplication.UpdatedAtUtc > DateTime.MinValue);

        // Status history assertions
        Assert.NotNull(_appRepo.AddedStatusHistory);
        Assert.Equal(1, _appRepo.AddedStatusHistory.ApplicationId);
        Assert.Equal("recruiter_test_1", _appRepo.AddedStatusHistory.ActorUserId);
        Assert.Equal("CONFIRMED", _appRepo.AddedStatusHistory.OldStatus);
        Assert.Equal("NO_SHOW", _appRepo.AddedStatusHistory.NewStatus);
        Assert.Equal("CANDIDATE_NO_SHOW", _appRepo.AddedStatusHistory.ReasonCode);
        Assert.Equal("Không có mặt khi điểm danh", _appRepo.AddedStatusHistory.Details);

        // In-app notification assertions
        Assert.NotNull(_appRepo.AddedNotification);
        Assert.Equal("seeker_123", _appRepo.AddedNotification.UserId);
        Assert.Equal("APPLICATION_NO_SHOW", _appRepo.AddedNotification.NotificationType);
        Assert.Equal("Ghi nhận vắng mặt ca làm việc (No-Show)", _appRepo.AddedNotification.Title);
        Assert.Contains("Phục vụ sự kiện", _appRepo.AddedNotification.Content);
        Assert.Contains("Không có mặt khi điểm danh", _appRepo.AddedNotification.Content);
        Assert.False(_appRepo.AddedNotification.IsRead);

        // Outbox notification assertions
        Assert.NotNull(_appRepo.AddedOutbox);
        Assert.Equal("APP_STATUS:1:NO_SHOW", _appRepo.AddedOutbox.EventKey);
        Assert.Equal("APPLICATION_NO_SHOW", _appRepo.AddedOutbox.EventType);
        Assert.Equal("seeker_123", _appRepo.AddedOutbox.RecipientUserId);
        Assert.Equal(1, _appRepo.AddedOutbox.ApplicationId);
        Assert.Equal(NotificationOutboxDeliveryStatus.Pending, _appRepo.AddedOutbox.DeliveryStatus);

        using var payloadDoc = JsonDocument.Parse(_appRepo.AddedOutbox.Payload);
        var root = payloadDoc.RootElement;
        Assert.Equal(1, root.GetProperty("applicationId").GetInt64());
        Assert.Equal(100, root.GetProperty("jobId").GetInt64());
        Assert.Equal(10, root.GetProperty("jobTimeSlotId").GetInt64());
        Assert.Equal("NO_SHOW", root.GetProperty("newStatus").GetString());

        // Result DTO assertions
        var dto = result.Value;
        Assert.NotNull(dto);
        Assert.Equal(1, dto.ApplicationId);
        Assert.Equal(100, dto.JobId);
        Assert.Equal(10, dto.JobTimeSlotId);
        Assert.Equal("seeker_123", dto.JobSeekerId);
        Assert.Equal(ApplicationStatus.Confirmed, dto.PreviousStatus);
        Assert.Equal(ApplicationStatus.NoShow, dto.CurrentStatus);
        Assert.Equal("CANDIDATE_NO_SHOW", dto.StatusReason);
        Assert.True(dto.UpdatedAtUtc > DateTime.MinValue);
        Assert.Equal("Candidate no-show has been recorded.", dto.Message);
        Assert.Equal(5, dto.ShiftVacancies);
    }

    [Fact]
    public async Task HandleAsync_CalculatesCapacityCorrectly_ReleasingVacanciesWhenNoShowRecorded()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var shift = CreateStartedShift(10, 100, vacancies: 3, hoursStartedAgo: 1);

        // app1: this applicant, was Confirmed, now becomes NoShow
        var app1 = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        // app2: another applicant, still Confirmed
        var app2 = CreateApplication(2, 100, 10, "seeker_2", ApplicationStatus.Confirmed, shift);

        _appRepo.ApplicationWithShiftToReturn = app1;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new ReportCandidateNoShowCommand("Bỏ ca không báo", 100, 1));

        Assert.True(result.IsSuccess);
        var dto = result.Value;
        Assert.Equal(3, dto.ShiftVacancies);
        // After app1 becomes NoShow, only app2 is Confirmed
        Assert.Equal(1, dto.ShiftConfirmedCount);
        Assert.Equal(0, dto.ShiftActiveOfferedCount);
        // Available: 3 - (1 + 0) = 2
        Assert.Equal(2, dto.ShiftAvailableVacancies);
    }

    // =========================================================================
    // 6. TRANSACTION ROLLBACK ON FAILURE TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_RollsBackTransactionAndRethrows_WhenUpdateApplicationFails()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var shift = CreateStartedShift();
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;
        _appRepo.ThrowOnUpdate = true;

        var handler = CreateHandler();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new ReportCandidateNoShowCommand("Ứng viên vắng mặt", 100, 1)));

        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.RollbackTransactionCalled);
        Assert.False(_unitOfWork.CommitTransactionCalled);
    }

    [Fact]
    public async Task HandleAsync_RollsBackTransactionAndRethrows_WhenAddStatusHistoryFails()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var shift = CreateStartedShift();
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;
        _appRepo.ThrowOnAddHistory = true;

        var handler = CreateHandler();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new ReportCandidateNoShowCommand("Ứng viên vắng mặt", 100, 1)));

        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.RollbackTransactionCalled);
        Assert.False(_unitOfWork.CommitTransactionCalled);
    }

    [Fact]
    public async Task HandleAsync_RollsBackTransactionAndRethrows_WhenAddNotificationWithOutboxFails()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var shift = CreateStartedShift();
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;
        _appRepo.ThrowOnAddNotification = true;

        var handler = CreateHandler();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new ReportCandidateNoShowCommand("Ứng viên vắng mặt", 100, 1)));

        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.RollbackTransactionCalled);
        Assert.False(_unitOfWork.CommitTransactionCalled);
    }

    [Fact]
    public async Task HandleAsync_RollsBackTransactionAndRethrows_WhenCommitTransactionFails()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var shift = CreateStartedShift();
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;
        _unitOfWork.ThrowOnCommit = true;

        var handler = CreateHandler();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new ReportCandidateNoShowCommand("Ứng viên vắng mặt", 100, 1)));

        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.RollbackTransactionCalled);
    }

    // =========================================================================
    // 7. CANCELLATION TOKEN PROPAGATION TEST
    // =========================================================================

    [Fact]
    public async Task HandleAsync_PropagatesCancellationToken_ToAllAsyncOperations()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var shift = CreateStartedShift(10, 100, vacancies: 2, hoursStartedAgo: 1);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        using var cts = new CancellationTokenSource();
        var token = cts.Token;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new ReportCandidateNoShowCommand("Ứng viên vắng mặt", 100, 1), token);

        Assert.True(result.IsSuccess);
        Assert.Equal(100, _jobRepo.CapturedJobId);
        Assert.Equal(token, _jobRepo.CapturedCancellationToken);
        Assert.Equal(100, _appRepo.CapturedJobId);
        Assert.Equal(1, _appRepo.CapturedApplicationId);
        Assert.Equal(token, _appRepo.CapturedCancellationToken);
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
        public Task<CampusJob.Application.Features.Offers.Models.OfferMutationSnapshot> GetOfferMutationSnapshotAsync(string owner,long selectedId,CancellationToken token=default)
        {
            var a=ApplicationWithShiftToReturn;
            return Task.FromResult(new CampusJob.Application.Features.Offers.Models.OfferMutationSnapshot(a is null?[]:[a],a?.JobTimeSlot is null?[]:[a.JobTimeSlot],a?.JobTimeSlot?.Applications.ToArray()??[]));
        }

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

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public bool BeginTransactionCalled { get; private set; }
        public bool CommitTransactionCalled { get; private set; }
        public bool RollbackTransactionCalled { get; private set; }
        public int SaveChangesCallCount { get; private set; }
        public CancellationToken CapturedCancellationToken { get; private set; }

        public bool ThrowOnBegin { get; set; }
        public bool ThrowOnCommit { get; set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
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
