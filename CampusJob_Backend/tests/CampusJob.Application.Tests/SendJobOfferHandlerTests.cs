using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Jobs.Commands.SendJobOffer;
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

public class SendJobOfferHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobRepository _jobRepo = new();
    private readonly FakeApplicationRepository _appRepo = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    private static DateTime StoredTime(DateTime value) => value.AddTicks(-(value.Ticks % TimeSpan.TicksPerSecond));

    private SendJobOfferHandler CreateHandler()
    {
        _appRepo.CurrentJob = () => _jobRepo.JobToReturn;
        return new SendJobOfferHandler(_currentUser, _jobRepo, _appRepo, _unitOfWork);
    }

    private static Job CreateSampleJob(string recruiterId = "recruiter_test_1", long jobId = 100, string title = "Phục vụ quán cà phê")
    {
        return new Job
        {
            Id = jobId,
            RecruiterId = recruiterId,
            Title = title,
            Status = JobStatus.Open, AiModerationStatus = JobAiModerationStatus.Approved,
            JobTimeSlots = new List<JobTimeSlot>(),
            JobCandidateCriteria = new List<JobCandidateCriterion>()
        };
    }

    private static JobTimeSlot CreateFutureShift(
        long shiftId = 10,
        long jobId = 100,
        int vacancies = 3,
        double hoursFromNow = 48)
    {
        var targetUtc = DateTime.UtcNow.AddHours(hoursFromNow);
        var targetVn = targetUtc.AddHours(7); // Vietnam UTC+7

        return new JobTimeSlot
        {
            Id = shiftId,
            JobId = jobId,
            WorkDate = DateOnly.FromDateTime(targetVn),
            StartTime = new TimeSpan(targetVn.Hour, targetVn.Minute, 0),
            EndTime = new TimeSpan((targetVn.Hour + 4) % 24, targetVn.Minute, 0),
            Vacancies = vacancies,
            Applications = new List<ApplicationEntity>()
        };
    }

    private static JobTimeSlot CreatePastShift(
        long shiftId = 10,
        long jobId = 100,
        int vacancies = 3,
        double hoursInPast = 24)
    {
        var targetUtc = DateTime.UtcNow.AddHours(-hoursInPast);
        var targetVn = targetUtc.AddHours(7);

        return new JobTimeSlot
        {
            Id = shiftId,
            JobId = jobId,
            WorkDate = DateOnly.FromDateTime(targetVn),
            StartTime = new TimeSpan(targetVn.Hour, targetVn.Minute, 0),
            EndTime = new TimeSpan((targetVn.Hour + 4) % 24, targetVn.Minute, 0),
            Vacancies = vacancies,
            Applications = new List<ApplicationEntity>()
        };
    }

    private static ApplicationEntity CreateApplication(
        long id = 1,
        long jobId = 100,
        long timeSlotId = 10,
        string seekerId = "seeker_test_1",
        ApplicationStatus status = ApplicationStatus.Pending,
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
            handler.HandleAsync(new SendJobOfferCommand(100, 1)));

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
            handler.HandleAsync(new SendJobOfferCommand(100, 1)));

        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsJobNotFound_WhenJobDoesNotExist()
    {
        _jobRepo.JobToReturn = null;
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SendJobOfferCommand(999, 1)));

        Assert.Equal(ErrorCode.JobNotFound.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsJobForbidden_WhenJobBelongsToDifferentRecruiter()
    {
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_other_user", 100);
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SendJobOfferCommand(100, 1)));

        Assert.Equal(ErrorCode.JobForbidden.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_AllowsAccess_WhenRecruiterIdMatchesCaseInsensitively()
    {
        _currentUser.UserId = "RECRUITER_TEST_1";
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);

        var shift = CreateFutureShift(10, 100, vacancies: 2, hoursFromNow: 48);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new SendJobOfferCommand(100, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationStatus.Offered, result.Value.CurrentStatus);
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
            handler.HandleAsync(new SendJobOfferCommand(100, 999)));

        Assert.Equal(ErrorCode.ApplicationNotFound.Code, ex.ErrorCode.Code);
    }

    [Theory]
    [InlineData(ApplicationStatus.Offered)]
    [InlineData(ApplicationStatus.Confirmed)]
    [InlineData(ApplicationStatus.Declined)]
    [InlineData(ApplicationStatus.OfferExpired)]
    [InlineData(ApplicationStatus.CancelledConflict)]
    [InlineData(ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.Withdrawn)]
    [InlineData(ApplicationStatus.Completed)]
    [InlineData(ApplicationStatus.NoShow)]
    public async Task HandleAsync_ThrowsApplicationInvalidStateTransition_WhenStatusIsNotPending(ApplicationStatus nonPendingStatus)
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var shift = CreateFutureShift(10, 100, vacancies: 2, hoursFromNow: 48);
        var app = CreateApplication(1, 100, 10, "seeker_1", nonPendingStatus, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SendJobOfferCommand(100, 1)));

        Assert.Equal(ErrorCode.ApplicationInvalidStateTransition.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsJobShiftNotFound_WhenJobTimeSlotIsNull()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending, shift: null);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SendJobOfferCommand(100, 1)));

        Assert.Equal(ErrorCode.JobShiftNotFound.Code, ex.ErrorCode.Code);
    }

    // =========================================================================
    // 3. SHIFT TIMING & CAPACITY VALIDATION TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ThrowsShiftAlreadyStartedCannotOffer_WhenShiftIsStrictlyInPast()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var shift = CreatePastShift(10, 100, vacancies: 3, hoursInPast: 24);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SendJobOfferCommand(100, 1)));

        Assert.Equal(ErrorCode.ShiftAlreadyStartedCannotOffer.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsShiftAlreadyStartedCannotOffer_WhenShiftStarted1MinuteAgo()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var shift = CreatePastShift(10, 100, vacancies: 3, hoursInPast: 0.05); // ~3 minutes ago
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SendJobOfferCommand(100, 1)));

        Assert.Equal(ErrorCode.ShiftAlreadyStartedCannotOffer.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsShiftVacanciesFull_WhenConfirmedApplicationsFillAllVacancies()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var shift = CreateFutureShift(10, 100, vacancies: 2, hoursFromNow: 48);

        // Add 2 Confirmed applications (Vacancies = 2, Available = 0)
        CreateApplication(101, 100, 10, "seeker_c1", ApplicationStatus.Confirmed, shift);
        CreateApplication(102, 100, 10, "seeker_c2", ApplicationStatus.Confirmed, shift);

        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SendJobOfferCommand(100, 1)));

        Assert.Equal(ErrorCode.ShiftVacanciesFull.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ThrowsShiftVacanciesFull_WhenConfirmedPlusActiveOffersFillAllVacancies()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var shift = CreateFutureShift(10, 100, vacancies: 2, hoursFromNow: 48);

        // 1 Confirmed + 1 Active Offer (expires in future)
        CreateApplication(101, 100, 10, "seeker_c1", ApplicationStatus.Confirmed, shift);

        var activeOffer = CreateApplication(102, 100, 10, "seeker_o1", ApplicationStatus.Offered, shift);
        activeOffer.OfferedAtUtc = DateTime.UtcNow.AddHours(-1);
        activeOffer.OfferExpiresAtUtc = DateTime.UtcNow.AddHours(5);

        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new SendJobOfferCommand(100, 1)));

        Assert.Equal(ErrorCode.ShiftVacanciesFull.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_Succeeds_WhenExpiredOffersExistAndVacanciesAreAvailable()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var shift = CreateFutureShift(10, 100, vacancies: 2, hoursFromNow: 48);

        // 1 Confirmed + 1 Expired Offer (OfferExpiresAtUtc in past -> does not count as active offer)
        CreateApplication(101, 100, 10, "seeker_c1", ApplicationStatus.Confirmed, shift);

        var expiredOffer = CreateApplication(102, 100, 10, "seeker_exp", ApplicationStatus.Offered, shift);
        expiredOffer.OfferedAtUtc = DateTime.UtcNow.AddHours(-2);
        expiredOffer.OfferExpiresAtUtc = DateTime.UtcNow.AddHours(-1);

        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new SendJobOfferCommand(100, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal(ApplicationStatus.Offered, result.Value.CurrentStatus);
        Assert.Equal(1, result.Value.ShiftConfirmedCount);
        Assert.Equal(1, result.Value.ShiftActiveOfferedCount); // our newly created offer
        Assert.Equal(0, result.Value.ShiftAvailableVacancies); // 2 - (1 + 1) = 0
    }

    [Fact]
    public async Task HandleAsync_ThrowsJobNoLongerAcceptingOffers_WhenJobIsClosed()
    {
        var job = CreateSampleJob("recruiter_test_1", 100);
        job.Status = JobStatus.Closed;
        _jobRepo.JobToReturn = job;
        var shift = CreateFutureShift(10, 100, vacancies: 2, hoursFromNow: 48);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending, shift);
        app.Job = job;
        _appRepo.ApplicationWithShiftToReturn = app;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CreateHandler().HandleAsync(new SendJobOfferCommand(100, 1)));

        Assert.Equal(ErrorCode.JobNoLongerAcceptingOffers.Code, ex.ErrorCode.Code);
    }

    // =========================================================================
    // 4. OFFER EXPIRATION DEADLINE CALCULATION TESTS (12h vs ShiftStart)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_SetsOfferExpiresAtUtcTo12HoursLater_WhenShiftStartsMoreThan12HoursInFuture()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        // Shift is in 48 hours (> 12 hours)
        var shift = CreateFutureShift(10, 100, vacancies: 3, hoursFromNow: 48);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var beforeCallUtc = StoredTime(DateTime.UtcNow);
        var handler = CreateHandler();
        var result = await handler.HandleAsync(new SendJobOfferCommand(100, 1));
        var afterCallUtc = StoredTime(DateTime.UtcNow);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value.OfferExpiresAtUtc);

        var expectedMin = beforeCallUtc.AddHours(12);
        var expectedMax = afterCallUtc.AddHours(12);
        Assert.Equal(result.Value.OfferedAtUtc!.Value.AddHours(12), result.Value.OfferExpiresAtUtc.Value);
        Assert.Equal(0, result.Value.OfferedAtUtc.Value.Ticks % TimeSpan.TicksPerSecond);
        Assert.InRange(result.Value.OfferExpiresAtUtc.Value, expectedMin, expectedMax);
    }

    [Fact]
    public async Task HandleAsync_SetsOfferExpiresAtUtcToShiftStart_WhenShiftStartsInLessThan12Hours()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        // Shift is in 5 hours (< 12 hours)
        var shift = CreateFutureShift(10, 100, vacancies: 3, hoursFromNow: 5);
        var expectedShiftStartUtc = VietnamTimeHelper.GetShiftStartUtc(shift);

        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new SendJobOfferCommand(100, 1));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value.OfferExpiresAtUtc);
        // Capped exactly at shiftStartUtc
        Assert.Equal(expectedShiftStartUtc, result.Value.OfferExpiresAtUtc.Value);
    }

    // =========================================================================
    // 5. SUCCESSFUL EXECUTION, TRANSACTION & DTO MAPPING TESTS
    // =========================================================================

    [Fact]
    public async Task HandleAsync_SuccessfullyExecutes_UpdatesApplicationAndCommitsTransaction()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100, "Nhân viên Bán Hàng");
        var shift = CreateFutureShift(10, 100, vacancies: 5, hoursFromNow: 30);
        var app = CreateApplication(42, 100, 10, "seeker_99", ApplicationStatus.Pending, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var beforeUtc = StoredTime(DateTime.UtcNow);
        var handler = CreateHandler();
        var result = await handler.HandleAsync(new SendJobOfferCommand(100, 42));
        var afterUtc = StoredTime(DateTime.UtcNow);

        Assert.True(result.IsSuccess);
        var dto = result.Value;

        // Verify DTO fields
        Assert.Equal(42, dto.ApplicationId);
        Assert.Equal(100, dto.JobId);
        Assert.Equal(10, dto.JobTimeSlotId);
        Assert.Equal("seeker_99", dto.JobSeekerId);
        Assert.Equal(ApplicationStatus.Pending, dto.PreviousStatus);
        Assert.Equal(ApplicationStatus.Offered, dto.CurrentStatus);
        Assert.Equal("RECRUITER_SENT_OFFER", dto.StatusReason);
        Assert.NotNull(dto.OfferedAtUtc);
        Assert.InRange(dto.OfferedAtUtc.Value, beforeUtc, afterUtc);
        Assert.NotNull(dto.OfferExpiresAtUtc);
        Assert.InRange(dto.UpdatedAtUtc, beforeUtc, afterUtc);
        Assert.Equal(5, dto.ShiftVacancies);
        Assert.Equal(0, dto.ShiftConfirmedCount);
        Assert.Equal(1, dto.ShiftActiveOfferedCount);
        Assert.Equal(4, dto.ShiftAvailableVacancies);
        Assert.False(string.IsNullOrWhiteSpace(dto.Message));

        // Verify UnitOfWork calls
        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.CommitTransactionCalled);
        Assert.False(_unitOfWork.RollbackTransactionCalled);

        // Verify Application entity update
        Assert.NotNull(_appRepo.UpdatedApplication);
        Assert.Equal(ApplicationStatus.Offered, _appRepo.UpdatedApplication.Status);
        Assert.Equal("RECRUITER_SENT_OFFER", _appRepo.UpdatedApplication.StatusReason);
        Assert.NotNull(_appRepo.UpdatedApplication.OfferedAtUtc);
        Assert.NotNull(_appRepo.UpdatedApplication.OfferExpiresAtUtc);
    }

    [Fact]
    public async Task HandleAsync_CreatesStatusHistoryRecord_WithCorrectFields()
    {
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100);
        var shift = CreateFutureShift(10, 100, vacancies: 2, hoursFromNow: 24);
        var app = CreateApplication(55, 100, 10, "seeker_abc", ApplicationStatus.Pending, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new SendJobOfferCommand(100, 55));

        Assert.True(result.IsSuccess);
        var history = _appRepo.AddedStatusHistory;
        Assert.NotNull(history);
        Assert.Equal(55, history.ApplicationId);
        Assert.Equal("recruiter_test_1", history.ActorUserId);
        Assert.Equal("PENDING", history.OldStatus);
        Assert.Equal("OFFERED", history.NewStatus);
        Assert.Equal("RECRUITER_SENT_OFFER", history.ReasonCode);
        Assert.Contains("Job offer issued", history.Details);
        Assert.Contains("UTC", history.Details);
    }

    [Fact]
    public async Task HandleAsync_CreatesNotificationAndOutbox_WithCorrectPayloadAndEventKey()
    {
        _jobRepo.JobToReturn = CreateSampleJob("recruiter_test_1", 100, "Nhân viên Kho");
        var shift = new JobTimeSlot
        {
            Id = 10,
            JobId = 100,
            WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
            StartTime = TimeSpan.FromHours(8),
            EndTime = TimeSpan.FromHours(12),
            Vacancies = 2
        };
        var app = CreateApplication(77, 100, 10, "seeker_xyz", ApplicationStatus.Pending, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new SendJobOfferCommand(100, 77));

        Assert.True(result.IsSuccess);

        // Verify In-App Notification
        var notif = _appRepo.AddedNotification;
        Assert.NotNull(notif);
        Assert.Equal("seeker_xyz", notif.UserId);
        Assert.Equal("JOB_OFFER_RECEIVED", notif.NotificationType);
        Assert.Equal("Bạn có lời mời nhận việc mới", notif.Title);
        Assert.Contains("Nhân viên Kho", notif.Content);
        Assert.False(notif.IsRead);

        // Verify Outbox Record
        var outbox = _appRepo.AddedOutbox;
        Assert.NotNull(outbox);
        Assert.Equal("APP_STATUS:77:OFFERED", outbox.EventKey);
        Assert.Equal("APPLICATION_OFFERED", outbox.EventType);
        Assert.Equal("seeker_xyz", outbox.RecipientUserId);
        Assert.Equal(77, outbox.ApplicationId);
        Assert.Equal(NotificationOutboxDeliveryStatus.Pending, outbox.DeliveryStatus);

        // Verify Outbox Payload JSON
        using var jsonDoc = JsonDocument.Parse(outbox.Payload);
        var root = jsonDoc.RootElement;
        Assert.Equal(77, root.GetProperty("applicationId").GetInt64());
        Assert.Equal(100, root.GetProperty("jobId").GetInt64());
        Assert.Equal(10, root.GetProperty("jobTimeSlotId").GetInt64());
        Assert.Equal("OFFERED", root.GetProperty("newStatus").GetString());
        Assert.Equal("/applications?tab=offers&applicationId=77", root.GetProperty("targetUrl").GetString());
        Assert.True(root.TryGetProperty("offerExpiresAtUtc", out var expiresElem));
        Assert.NotNull(expiresElem.GetString());
    }

    // =========================================================================
    // 6. ERROR ROLLBACK TESTS (Unit of Work resilience)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_RollsBackTransactionAndRethrows_WhenUpdateAsyncFails()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var shift = CreateFutureShift(10, 100, vacancies: 2, hoursFromNow: 24);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending, shift);
        _appRepo.ApplicationWithShiftToReturn = app;
        _appRepo.ThrowOnUpdate = true;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new SendJobOfferCommand(100, 1)));

        Assert.Equal("Update failed", ex.Message);
        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.RollbackTransactionCalled);
        Assert.False(_unitOfWork.CommitTransactionCalled);
    }

    [Fact]
    public async Task HandleAsync_RollsBackTransactionAndRethrows_WhenAddStatusHistoryFails()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var shift = CreateFutureShift(10, 100, vacancies: 2, hoursFromNow: 24);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending, shift);
        _appRepo.ApplicationWithShiftToReturn = app;
        _appRepo.ThrowOnAddHistory = true;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new SendJobOfferCommand(100, 1)));

        Assert.Equal("Add history failed", ex.Message);
        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.RollbackTransactionCalled);
        Assert.False(_unitOfWork.CommitTransactionCalled);
    }

    [Fact]
    public async Task HandleAsync_RollsBackTransactionAndRethrows_WhenAddNotificationWithOutboxFails()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var shift = CreateFutureShift(10, 100, vacancies: 2, hoursFromNow: 24);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending, shift);
        _appRepo.ApplicationWithShiftToReturn = app;
        _appRepo.ThrowOnAddNotification = true;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new SendJobOfferCommand(100, 1)));

        Assert.Equal("Add notification failed", ex.Message);
        Assert.True(_unitOfWork.BeginTransactionCalled);
        Assert.True(_unitOfWork.RollbackTransactionCalled);
        Assert.False(_unitOfWork.CommitTransactionCalled);
    }

    [Fact]
    public async Task HandleAsync_RollsBackTransactionAndRethrows_WhenCommitTransactionFails()
    {
        _jobRepo.JobToReturn = CreateSampleJob();
        var shift = CreateFutureShift(10, 100, vacancies: 2, hoursFromNow: 24);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending, shift);
        _appRepo.ApplicationWithShiftToReturn = app;
        _unitOfWork.ThrowOnCommit = true;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.HandleAsync(new SendJobOfferCommand(100, 1)));

        Assert.Equal("Commit failed", ex.Message);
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
        var shift = CreateFutureShift(10, 100, vacancies: 2, hoursFromNow: 24);
        var app = CreateApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending, shift);
        _appRepo.ApplicationWithShiftToReturn = app;

        using var cts = new CancellationTokenSource();
        var token = cts.Token;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new SendJobOfferCommand(100, 1), token);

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
        public ApplicationEntity? ApplicationWithShiftToReturn { get; set; }
        public Func<Job?> CurrentJob { get; set; } = () => null;
        public Task<CampusJob.Application.Features.Offers.Models.OfferMutationSnapshot> GetOfferMutationSnapshotAsync(string owner, long selectedId, CancellationToken cancellationToken = default)
        {
            var item = ApplicationWithShiftToReturn!;
            item.Job = CurrentJob()!;
            return Task.FromResult(new CampusJob.Application.Features.Offers.Models.OfferMutationSnapshot(
                new[] { item }, new[] { item.JobTimeSlot }, item.JobTimeSlot.Applications.ToArray()));
        }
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
