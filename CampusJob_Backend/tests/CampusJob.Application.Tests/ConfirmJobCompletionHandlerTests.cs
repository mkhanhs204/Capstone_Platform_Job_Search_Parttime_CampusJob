using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Jobs.Commands.ConfirmJobCompletion;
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

public class ConfirmJobCompletionHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobRepository _jobRepo = new();
    private readonly FakeApplicationRepository _appRepo = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    [Theory]
    [InlineData(-2, 5, true)]
    [InlineData(2, 10, false)]
    public async Task HandleAsync_RequiresRecurringFirstOccurrenceToEndBeforeCompletion(int startDayOffset, int endDayOffset, bool shouldSucceed)
    {
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(startDayOffset));
        var end = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(endDayOffset));
        var group = new JobRecurringShift
        {
            Id = 21, ShiftName = "Ca đêm", StartDate = start, EndDate = end, DaysOfWeek = "[1,2,3,4,5,6,7]",
            StartTime = TimeSpan.FromHours(22), EndTime = TimeSpan.FromHours(2), Vacancies = 2
        };
        var job = CreateSampleJob();
        job.JobType = JobType.RecurringParttime;
        _jobRepo.JobToReturn = job;
        var application = CreateApplication();
        application.JobTimeSlotId = null;
        application.JobRecurringShiftId = group.Id;
        application.JobRecurringShift = group;
        group.Applications.Add(application);
        _appRepo.ApplicationWithShiftToReturn = application;
        var command = new ConfirmJobCompletionCommand(job.Id, application.Id);

        if (!shouldSucceed)
        {
            var error = await Assert.ThrowsAsync<AppException>(() => CreateHandler().HandleAsync(command));
            Assert.Equal(ErrorCode.ShiftNotEndedCannotComplete, error.ErrorCode);
            Assert.Equal(ApplicationStatus.Confirmed, application.Status);
            Assert.False(_unitOfWork.BeginTransactionCalled);
            return;
        }

        var result = await CreateHandler().HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationStatus.Completed, result.Value.CurrentStatus);
        Assert.Equal(group.Id, result.Value.JobRecurringShiftId);
        Assert.Equal(group.ShiftName, result.Value.RecurringShiftName);
        Assert.Equal(1, result.Value.ShiftAvailableVacancies);
        Assert.Equal("COMPLETED", _appRepo.AddedStatusHistory!.NewStatus);
        Assert.NotNull(_appRepo.AddedOutbox);
    }

    [Fact]
    public async Task HandleAsync_CompletesProjectWithoutRequiringAShift()
    {
        var job = CreateSampleJob();
        job.JobType = JobType.ProjectDeadline;
        job.Deadline = DateTime.UtcNow.AddDays(10);
        job.Vacancies = 6;
        _jobRepo.JobToReturn = job;
        var application = CreateApplication();
        application.JobTimeSlotId = null;
        var activeOffer = CreateApplication(id: 4, status: ApplicationStatus.Offered);
        activeOffer.OfferedAtUtc = DateTime.UtcNow.AddHours(-2);
        activeOffer.OfferExpiresAtUtc = DateTime.UtcNow.AddHours(1);
        var expiredOffer = CreateApplication(id: 5, status: ApplicationStatus.Offered);
        expiredOffer.OfferedAtUtc = DateTime.UtcNow.AddHours(-2);
        expiredOffer.OfferExpiresAtUtc = DateTime.UtcNow.AddHours(-1);
        job.Applications =
        [
            application,
            CreateApplication(id: 2, status: ApplicationStatus.Completed),
            CreateApplication(id: 3, status: ApplicationStatus.Offered),
            activeOffer,
            expiredOffer
        ];
        _appRepo.ApplicationWithShiftToReturn = application;

        var result = await CreateHandler().HandleAsync(new ConfirmJobCompletionCommand(job.Id, application.Id));

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationStatus.Completed, result.Value.CurrentStatus);
        Assert.Null(result.Value.JobTimeSlotId);
        Assert.Equal((6, 2, 2, 2),
            (result.Value.ShiftVacancies, result.Value.ShiftConfirmedCount, result.Value.ShiftActiveOfferedCount, result.Value.ShiftAvailableVacancies));
        Assert.Equal("COMPLETED", _appRepo.AddedStatusHistory!.NewStatus);
        Assert.NotNull(_appRepo.AddedNotification);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowOutcomeGracePeriodExpired_WhenSpecificShiftEndedOver72HoursAgo()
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
            CreateHandler().HandleAsync(new ConfirmJobCompletionCommand(job.Id, application.Id)));

        Assert.Equal(ErrorCode.OutcomeGracePeriodExpired, ex.ErrorCode);
        Assert.Equal(ApplicationStatus.Confirmed, application.Status);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowOutcomeGracePeriodExpired_WhenProjectDeadlinePassedOver72HoursAgo()
    {
        var job = CreateSampleJob();
        job.JobType = JobType.ProjectDeadline;
        job.Deadline = DateTime.UtcNow.AddHours(-73);
        _jobRepo.JobToReturn = job;
        var application = CreateApplication();
        application.JobTimeSlotId = null;
        _appRepo.ApplicationWithShiftToReturn = application;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CreateHandler().HandleAsync(new ConfirmJobCompletionCommand(job.Id, application.Id)));

        Assert.Equal(ErrorCode.OutcomeGracePeriodExpired, ex.ErrorCode);
    }

    private ConfirmJobCompletionHandler CreateHandler()
    {
        _appRepo.SnapshotJob = _jobRepo.JobToReturn;
        return new ConfirmJobCompletionHandler(_currentUser, _jobRepo, _appRepo, _unitOfWork);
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

    private static JobTimeSlot CreateEndedShift(
        long shiftId = 10,
        long jobId = 100,
        int vacancies = 3,
        double hoursEndedAgo = 2)
    {
        var endUtc = DateTime.UtcNow.AddHours(-hoursEndedAgo);
        var endVn = endUtc.AddHours(7); // Vietnam UTC+7
        var startVn = endVn.AddHours(-4);

        return new JobTimeSlot
        {
            Id = shiftId,
            JobId = jobId,
            WorkDate = DateOnly.FromDateTime(startVn),
            StartTime = new TimeSpan(startVn.Hour, startVn.Minute, 0),
            EndTime = new TimeSpan(endVn.Hour, endVn.Minute, 0),
            Vacancies = vacancies,
            Applications = new List<ApplicationEntity>()
        };
    }

    private static JobTimeSlot CreateOngoingOrFutureShift(
        long shiftId = 10,
        long jobId = 100,
        int vacancies = 3,
        double hoursUntilEnd = 2)
    {
        var endUtc = DateTime.UtcNow.AddHours(hoursUntilEnd);
        var endVn = endUtc.AddHours(7);
        var startVn = endVn.AddHours(-4);

        return new JobTimeSlot
        {
            Id = shiftId,
            JobId = jobId,
            WorkDate = DateOnly.FromDateTime(startVn),
            StartTime = new TimeSpan(startVn.Hour, startVn.Minute, 0),
            EndTime = new TimeSpan(endVn.Hour, endVn.Minute, 0),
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
            handler.HandleAsync(new ConfirmJobCompletionCommand(100, 1)));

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
            handler.HandleAsync(new ConfirmJobCompletionCommand(100, 1)));

        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsJobNotFound_WhenJobDoesNotExist()
    {
        _jobRepo.JobToReturn = null;
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ConfirmJobCompletionCommand(999, 1)));

        Assert.Equal(ErrorCode.JobNotFound.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsJobForbidden_WhenJobBelongsToDifferentRecruiter()
    {
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_other_user", 100);
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ConfirmJobCompletionCommand(100, 1)));

        Assert.Equal(ErrorCode.JobForbidden.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_AllowsAccess_WhenRecruiterIdMatchesCaseInsensitively()
    {
        _currentUser.UserId = "RECRUITER_TEST_1";
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);

        var shift = CreateEndedShift(10, 100, vacancies: 2, hoursEndedAgo: 2);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new ConfirmJobCompletionCommand(100, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationStatus.Completed, result.Value.CurrentStatus);
    }

    // =========================================================================
    // 2. APPLICATION EXISTENCE & STATE TRANSITION TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ThrowsApplicationNotFound_WhenApplicationDoesNotExist()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        _appRepo.ApplicationWithShiftToReturn = null;
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ConfirmJobCompletionCommand(100, 999)));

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
    public async Task HandleAsync_ThrowsApplicationInvalidStateTransition_WhenStatusIsNotConfirmed(ApplicationStatus nonConfirmedStatus)
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var shift = CreateEndedShift(10, 100, vacancies: 2, hoursEndedAgo: 2);
        var app = CreateApplication(1, 100, 10, "seeker_1", nonConfirmedStatus, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ConfirmJobCompletionCommand(100, 1)));

        Assert.Equal(ErrorCode.ApplicationInvalidStateTransition.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsJobShiftNotFound_WhenJobTimeSlotIsNull()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift: null);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ConfirmJobCompletionCommand(100, 1)));

        Assert.Equal(ErrorCode.JobShiftNotFound.Code, ex.ErrorCode.Code);
    }

    // =========================================================================
    // 3. SHIFT TIMING VALIDATION (Shift End Time)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ThrowsShiftNotEndedCannotComplete_WhenShiftHasNotEndedYet()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        // Shift ends 2 hours in the future
        var shift = CreateOngoingOrFutureShift(10, 100, vacancies: 2, hoursUntilEnd: 2);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ConfirmJobCompletionCommand(100, 1)));

        Assert.Equal(ErrorCode.ShiftNotEndedCannotComplete.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsShiftNotEndedCannotComplete_WhenShiftEndsIn1Minute()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        // Shift ends in ~3 minutes
        var shift = CreateOngoingOrFutureShift(10, 100, vacancies: 2, hoursUntilEnd: 0.05);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ConfirmJobCompletionCommand(100, 1)));

        Assert.Equal(ErrorCode.ShiftNotEndedCannotComplete.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_Succeeds_WhenShiftHasAlreadyEnded()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        // Shift ended 1 hour ago
        var shift = CreateEndedShift(10, 100, vacancies: 2, hoursEndedAgo: 1);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new ConfirmJobCompletionCommand(100, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationStatus.Completed, result.Value.CurrentStatus);
    }

    [Fact]
    public async Task HandleAsync_ThrowsShiftNotEndedCannotComplete_WhenOvernightShiftEndsTomorrowMorning()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        // Overnight shift starting today 22:00 and ending tomorrow 06:00 (+1 day)
        var shift = new JobTimeSlot
        {
            Id = 10,
            JobId = 100,
            WorkDate = todayVn,
            StartTime = new TimeSpan(22, 0, 0),
            EndTime = new TimeSpan(6, 0, 0),
            Vacancies = 2,
            Applications = new List<ApplicationEntity>()
        };
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ConfirmJobCompletionCommand(100, 1)));

        Assert.Equal(ErrorCode.ShiftNotEndedCannotComplete.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_Succeeds_WhenOvernightShiftEndedOnPreviousMorning()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var twoDaysAgoVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(-2);
        // Overnight shift starting 2 days ago at 22:00 and ending yesterday at 06:00 (+1 day)
        var shift = new JobTimeSlot
        {
            Id = 10,
            JobId = 100,
            WorkDate = twoDaysAgoVn,
            StartTime = new TimeSpan(22, 0, 0),
            EndTime = new TimeSpan(6, 0, 0),
            Vacancies = 2,
            Applications = new List<ApplicationEntity>()
        };
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new ConfirmJobCompletionCommand(100, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationStatus.Completed, result.Value.CurrentStatus);
    }

    // =========================================================================
    // 4. SUCCESSFUL EXECUTION, TRANSACTION & DTO MAPPING TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_SuccessfullyExecutes_UpdatesApplicationAndCommitsTransaction()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100, "Nhân viên Pha chế");
        var shift = CreateEndedShift(10, 100, vacancies: 5, hoursEndedAgo: 3);
        var app = CreateApplication(42, 100, 10, "seeker_99", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var beforeUtc = DateTime.UtcNow;
        var handler = CreateHandler();
        var result = await handler.HandleAsync(new ConfirmJobCompletionCommand(100, 42));
        var afterUtc = DateTime.UtcNow;

        Assert.True(result.IsSuccess);
        var dto = result.Value;

        // Verify DTO fields
        Assert.Equal(42, dto.ApplicationId);
        Assert.Equal(100, dto.JobId);
        Assert.Equal(10, dto.JobTimeSlotId);
        Assert.Equal("seeker_99", dto.JobSeekerId);
        Assert.Equal(ApplicationStatus.Confirmed, dto.PreviousStatus);
        Assert.Equal(ApplicationStatus.Completed, dto.CurrentStatus);
        Assert.Equal("SHIFT_COMPLETED", dto.StatusReason);
        Assert.NotNull(dto.CompletedAtUtc);
        Assert.InRange(dto.CompletedAtUtc.Value, beforeUtc, afterUtc);
        Assert.InRange(dto.UpdatedAtUtc, beforeUtc, afterUtc);
        Assert.Equal(5, dto.ShiftVacancies);
        Assert.Equal(1, dto.ShiftConfirmedCount); // COMPLETED status counts towards ConfirmedCount in capacity stats
        Assert.Equal(0, dto.ShiftActiveOfferedCount);
        Assert.Equal(4, dto.ShiftAvailableVacancies);
        Assert.Equal("Work shift completion confirmed. You can now submit a rating and review for this candidate.", dto.Message);

        // Verify UnitOfWork calls
        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.CommitTransactionCalled);
        Assert.False(_unitOfWork.RollbackTransactionCalled);

        // Verify Application entity update
        Assert.NotNull(_appRepo.UpdatedApplication);
        Assert.Equal(ApplicationStatus.Completed, _appRepo.UpdatedApplication.Status);
        Assert.Equal("SHIFT_COMPLETED", _appRepo.UpdatedApplication.StatusReason);
        Assert.NotNull(_appRepo.UpdatedApplication.CompletedAtUtc);
        Assert.InRange(_appRepo.UpdatedApplication.CompletedAtUtc.Value, beforeUtc, afterUtc);
    }

    [Fact]
    public async Task HandleAsync_CreatesStatusHistoryRecord_WithCorrectFields()
    {
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var shift = CreateEndedShift(10, 100, vacancies: 2, hoursEndedAgo: 1);
        var app = CreateApplication(55, 100, 10, "seeker_abc", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new ConfirmJobCompletionCommand(100, 55));

        Assert.True(result.IsSuccess);
        var history = _appRepo.AddedStatusHistory;
        Assert.NotNull(history);
        Assert.Equal(55, history.ApplicationId);
        Assert.Equal("recruiter_test_1", history.ActorUserId);
        Assert.Equal("CONFIRMED", history.OldStatus);
        Assert.Equal("COMPLETED", history.NewStatus);
        Assert.Equal("SHIFT_COMPLETED", history.ReasonCode);
        Assert.Equal("Recruiter confirmed that the candidate completed the scheduled work shift.", history.Details);
    }

    [Fact]
    public async Task HandleAsync_CreatesNotificationAndOutbox_WithCorrectPayloadAndEventKey()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100, "Nhân viên Thu ngân");
        var shift = CreateEndedShift(10, 100, vacancies: 2, hoursEndedAgo: 2);
        var app = CreateApplication(77, 100, 10, "seeker_xyz", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new ConfirmJobCompletionCommand(100, 77));

        Assert.True(result.IsSuccess);

        // Verify In-App Notification
        var notif = _appRepo.AddedNotification;
        Assert.NotNull(notif);
        Assert.Equal("seeker_xyz", notif.UserId);
        Assert.Equal("SHIFT_COMPLETED", notif.NotificationType);
        Assert.Equal("Xác nhận hoàn thành ca làm việc", notif.Title);
        Assert.Contains("Nhân viên Thu ngân", notif.Content);
        Assert.False(notif.IsRead);

        // Verify Outbox Record
        var outbox = _appRepo.AddedOutbox;
        Assert.NotNull(outbox);
        Assert.Equal("APP_STATUS:77:COMPLETED", outbox.EventKey);
        Assert.Equal("APPLICATION_COMPLETED", outbox.EventType);
        Assert.Equal("seeker_xyz", outbox.RecipientUserId);
        Assert.Equal(77, outbox.ApplicationId);
        Assert.Equal(NotificationOutboxDeliveryStatus.Pending, outbox.DeliveryStatus);

        // Verify Outbox Payload JSON
        using var jsonDoc = JsonDocument.Parse(outbox.Payload);
        var root = jsonDoc.RootElement;
        Assert.Equal(77, root.GetProperty("applicationId").GetInt64());
        Assert.Equal(100, root.GetProperty("jobId").GetInt64());
        Assert.Equal(10, root.GetProperty("jobTimeSlotId").GetInt64());
        Assert.Equal("COMPLETED", root.GetProperty("newStatus").GetString());
        Assert.True(root.TryGetProperty("completedAtUtc", out var completedElem));
        Assert.NotNull(completedElem.GetString());
    }

    // =========================================================================
    // 5. ERROR ROLLBACK TESTS (Unit of Work resilience)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_RollsBackTransactionAndRethrows_WhenUpdateAsyncFails()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var shift = CreateEndedShift(10, 100, vacancies: 2, hoursEndedAgo: 2);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;
        _appRepo.ThrowOnUpdate = true;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new ConfirmJobCompletionCommand(100, 1)));

        Assert.Equal("Update failed", ex.Message);
        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.RollbackTransactionCalled);
        Assert.False(_unitOfWork.CommitTransactionCalled);
    }

    [Fact]
    public async Task HandleAsync_RollsBackTransactionAndRethrows_WhenAddStatusHistoryFails()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var shift = CreateEndedShift(10, 100, vacancies: 2, hoursEndedAgo: 2);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;
        _appRepo.ThrowOnAddHistory = true;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new ConfirmJobCompletionCommand(100, 1)));

        Assert.Equal("Add history failed", ex.Message);
        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.RollbackTransactionCalled);
        Assert.False(_unitOfWork.CommitTransactionCalled);
    }

    [Fact]
    public async Task HandleAsync_RollsBackTransactionAndRethrows_WhenAddNotificationWithOutboxFails()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var shift = CreateEndedShift(10, 100, vacancies: 2, hoursEndedAgo: 2);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;
        _appRepo.ThrowOnAddNotification = true;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new ConfirmJobCompletionCommand(100, 1)));

        Assert.Equal("Add notification failed", ex.Message);
        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.RollbackTransactionCalled);
        Assert.False(_unitOfWork.CommitTransactionCalled);
    }

    [Fact]
    public async Task HandleAsync_RollsBackTransactionAndRethrows_WhenCommitTransactionFails()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var shift = CreateEndedShift(10, 100, vacancies: 2, hoursEndedAgo: 2);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;
        _unitOfWork.ThrowOnCommit = true;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new ConfirmJobCompletionCommand(100, 1)));

        Assert.Equal("Commit failed", ex.Message);
        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.RollbackTransactionCalled);
    }

    // =========================================================================
    // 6. CANCELLATION TOKEN PROPAGATION TEST
    // =========================================================================

    [Fact]
    public async Task HandleAsync_PropagatesCancellationToken_ToAllAsyncOperations()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var shift = CreateEndedShift(10, 100, vacancies: 2, hoursEndedAgo: 2);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Confirmed, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        using var cts = new CancellationTokenSource();
        var token = cts.Token;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new ConfirmJobCompletionCommand(100, 1), token);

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
        public Job? SnapshotJob { get; set; }
        public Task<CampusJob.Application.Features.Offers.Models.OfferMutationSnapshot> GetOfferMutationSnapshotAsync(string owner,long selectedId,CancellationToken token=default)
        {
            var a=ApplicationWithShiftToReturn;
            if (a is not null && SnapshotJob is not null) a.Job = SnapshotJob;
            if (a?.JobRecurringShift is { } group && SnapshotJob is not null) { group.JobId = SnapshotJob.Id; group.Job = SnapshotJob; }
            var rows = (SnapshotJob?.Applications ?? []).Concat(a?.JobRecurringShift?.Applications ?? [])
                .Concat(a?.JobTimeSlot?.Applications ?? []).ToArray();
            if (SnapshotJob?.JobType == JobType.ProjectDeadline)
                foreach (var row in rows) { row.Job = SnapshotJob; row.JobTimeSlotId = null; row.JobTimeSlot = null; }
            return Task.FromResult(new CampusJob.Application.Features.Offers.Models.OfferMutationSnapshot(a is null?[]:[a],a?.JobTimeSlot is null?[]:[a.JobTimeSlot],rows));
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
