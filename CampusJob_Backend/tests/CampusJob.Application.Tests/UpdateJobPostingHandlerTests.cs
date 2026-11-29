using ApplicationEntity = CampusJob.Domain.Entities.Application;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Application.Features.Moderation.DTOs;
using System.Text.Json;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;
using Xunit;

namespace CampusJob.Application.Tests;

public class UpdateJobPostingHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobRepository _jobRepo = new();
    private readonly FakeRecruiterRepository _recruiterRepo = new();
    private readonly FakeLocationService _locationService = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeNotificationOutboxRepository _outboxRepo = new();
    private readonly UpdateJobPostingValidator _validator = new();
    private readonly JobAiClientStub _aiClient = new();

    [Theory]
    [InlineData(JobType.SpecificShift)]
    [InlineData(null)]
    public async Task HandleAsync_RejectsInvalidProjectUpdatesBeforeMutatingTheJob(JobType? suppliedJobType)
    {
        var job = CreateSampleJob();
        job.JobType = JobType.ProjectDeadline;
        job.SalaryType = SalaryType.Project;
        job.Deadline = DateTime.UtcNow.AddDays(20);
        job.JobTimeSlots.Clear();
        _jobRepo.JobToReturn = job;
        var originalDeadline = job.Deadline;
        var originalSalary = job.Salary;
        var command = CreateValidCommand() with
        {
            JobType = suppliedJobType, SalaryType = SalaryType.Hourly, Salary = 30000
        };

        var error = await Assert.ThrowsAsync<ValidationException>(() => CreateHandler().HandleAsync(command));

        Assert.Equal(suppliedJobType.HasValue, error.Errors.ContainsKey("JobType"));
        Assert.Contains("SalaryType", error.Errors.Keys);
        Assert.Contains("Deadline", error.Errors.Keys);
        Assert.Equal((JobType.ProjectDeadline, SalaryType.Project, originalSalary, originalDeadline),
            (job.JobType, job.SalaryType, job.Salary, job.Deadline));
        Assert.Equal(0, _aiClient.Calls);
    }

    [Theory]
    [InlineData(JobType.SpecificShift, false)]
    [InlineData(JobType.SpecificShift, true)]
    [InlineData(JobType.RecurringParttime, false)]
    [InlineData(JobType.RecurringParttime, true)]
    [InlineData(JobType.ProjectDeadline, false)]
    [InlineData(JobType.ProjectDeadline, true)]
    public async Task HandleAsync_ValidatesUpdatesUsingStoredJobType(JobType jobType, bool includeJobType)
    {
        var job = CreateSampleJob(status: JobStatus.Draft);
        var command = CreateValidCommand();
        if (jobType == JobType.RecurringParttime)
        {
            (job, command, _) = CreateRecurringUpdate();
        }
        else if (jobType == JobType.ProjectDeadline)
        {
            job.JobTimeSlots.Clear();
            command = command with
            {
                SalaryType = SalaryType.Project, Salary = 2500000, Deadline = DateTime.UtcNow.AddDays(14),
                Vacancies = 4, Shifts = []
            };
        }
        job.JobType = jobType;
        _jobRepo.JobToReturn = job;

        var result = await CreateHandler().HandleAsync(command with { JobType = includeJobType ? jobType : null });

        Assert.True(result.IsSuccess);
        Assert.Equal(jobType, job.JobType);
        Assert.Equal(command.SalaryType, job.SalaryType);
        Assert.Equal(command.Deadline, job.Deadline);
    }

    private UpdateJobPostingHandler CreateHandler(
        IModerationNotificationService? notifications = null,
        ISystemAudit? audit = null)
    {
        return new UpdateJobPostingHandler(
            _currentUser,
            _jobRepo,
            _recruiterRepo,
            _locationService,
            _unitOfWork,
            _validator,
            new AnalyzeJobHandler(_aiClient, new()),
            moderationNotifications: notifications,
            notificationOutboxRepository: _outboxRepo,
            audit: audit);
    }

    private static ApplicationEntity CreateApplication(
        long id,
        ApplicationStatus status,
        DateTime? offerExpiresAtUtc = null,
        string jobSeekerId = "seeker_1")
    {
        var app = new ApplicationEntity
        {
            Id = id,
            JobSeekerId = jobSeekerId,
            OfferExpiresAtUtc = offerExpiresAtUtc
        };

        if (status != ApplicationStatus.Pending)
        {
            app.MoveToTestStatus(status);
        }

        return app;
    }

    private static Job CreateSampleJob(string recruiterId = "recruiter_test_1", JobStatus status = JobStatus.Open)
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        return new Job
        {
            Id = 100,
            RecruiterId = recruiterId,
            CategoryId = 1,
            Title = "Gia sư toán cấp 2",
            Description = "Dạy kèm toán cho học sinh lớp 8",
            Requirements = "Có kinh nghiệm",
            Urgent = false,
            Address = "123 Lê Văn Việt, TP Thủ Đức",
            Location = new Point(106.8099, 10.8412) { SRID = 4326 },
            Salary = 150000,
            Status = status,
            IsHidden = false,
            AiModerationStatus = JobAiModerationStatus.Approved,
            AiConfidenceScore = 95,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
            CreatedAtUtc = DateTime.UtcNow.AddDays(-2),
            ExpiredAtUtc = DateTime.UtcNow.AddDays(10),
            JobTimeSlots = new List<JobTimeSlot>
            {
                new()
                {
                    Id = 1,
                    JobId = 100,
                    WorkDate = tomorrow,
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(11, 30, 0),
                    Vacancies = 3,
                    Applications = new List<ApplicationEntity>()
                }
            },
            JobCandidateCriteria = new List<JobCandidateCriterion>
            {
                new() { Id = 50, JobId = 100, CriterionName = "Năm sinh viên", CriterionValue = "Năm 2 trở lên", IsRequired = true }
            },
            Applications = new List<ApplicationEntity>()
        };
    }

    private static UpdateJobPostingCommand CreateValidCommand(long jobId = 100)
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        return new UpdateJobPostingCommand
        {
            JobId = jobId,
            CategoryId = 1,
            Title = "Gia sư toán cấp 2",
            Description = "Dạy kèm toán cho học sinh lớp 8",
            Requirements = "Có kinh nghiệm",
            Urgent = false,
            Address = "123 Lê Văn Việt, TP Thủ Đức",
            Latitude = 10.8412,
            Longitude = 106.8099,
            Salary = 150000,
            ExpiredAtUtc = DateTime.UtcNow.AddHours(6),
            PublishNow = false,
            Shifts = new List<UpdateJobShiftInput>
            {
                new()
                {
                    Id = 1,
                    WorkDate = tomorrow,
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(11, 30, 0),
                    Vacancies = 3
                }
            },
            CandidateCriteria = new List<UpdateJobCriterionInput>
            {
                new() { Id = 50, CriterionName = "Năm sinh viên", CriterionValue = "Năm 2 trở lên", IsRequired = true }
            }
        };
    }

    private static (Job Job, UpdateJobPostingCommand Command, UpdateRecurringShiftInput Existing) CreateRecurringUpdate()
    {
        var job = CreateSampleJob(status: JobStatus.Draft);
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        var input = new UpdateRecurringShiftInput(11, "Ca sáng", "[1,3]", TimeSpan.FromHours(8),
            TimeSpan.FromHours(11), start, start.AddDays(30), 3);
        job.JobType = JobType.RecurringParttime;
        job.JobTimeSlots.Clear();
        job.RecurringShifts.Add(new JobRecurringShift
        {
            Id = input.Id!.Value, JobId = job.Id, ShiftName = input.ShiftName, DaysOfWeek = input.DaysOfWeek,
            StartTime = input.StartTime, EndTime = input.EndTime, StartDate = input.StartDate,
            EndDate = input.EndDate, Vacancies = input.Vacancies
        });
        var command = CreateValidCommand() with
        {
            JobType = JobType.RecurringParttime, SalaryType = SalaryType.Monthly, Salary = 3000000,
            Shifts = [], RecurringShifts = [input]
        };
        return (job, command, input);
    }

    [Fact]
    public async Task HandleAsync_UpdatesAddsAndRemovesUnreservedRecurringGroups()
    {
        var (job, command, existing) = CreateRecurringUpdate();
        job.RecurringShifts.Add(new JobRecurringShift { Id = 12, JobId = job.Id });
        _jobRepo.JobToReturn = job;
        var newGroup = existing with { Id = null, ShiftName = "  Ca chiều  ", StartTime = TimeSpan.FromHours(14), EndTime = TimeSpan.FromHours(17) };
        command = command with { RecurringShifts = [existing with { ShiftName = "", Vacancies = 5 }, newGroup] };

        var result = await CreateHandler().HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Collection(job.RecurringShifts,
            shift =>
            {
                Assert.Equal(11L, shift.Id);
                Assert.Equal(5, shift.Vacancies);
                Assert.Contains("08:00", shift.ShiftName);
            },
            shift =>
            {
                Assert.Equal(job.Id, shift.JobId);
                Assert.Equal("Ca chiều", shift.ShiftName);
                Assert.Equal((newGroup.StartDate, newGroup.EndDate, newGroup.StartTime, newGroup.EndTime),
                    (shift.StartDate, shift.EndDate, shift.StartTime, shift.EndTime));
            });
    }

    [Theory]
    [InlineData("remove")]
    [InlineData("start-time")]
    [InlineData("end-time")]
    [InlineData("start-date")]
    [InlineData("end-date")]
    [InlineData("days")]
    [InlineData("capacity")]
    [InlineData("unknown")]
    public async Task HandleAsync_RejectsInvalidRecurringGroupChanges(string change)
    {
        var (job, command, existing) = CreateRecurringUpdate();
        var group = Assert.Single(job.RecurringShifts);
        group.Applications.Add(CreateApplication(1, ApplicationStatus.Confirmed));
        group.Applications.Add(CreateApplication(2, ApplicationStatus.Offered, DateTime.UtcNow.AddHours(1)));
        _jobRepo.JobToReturn = job;
        var (input, expected) = change switch
        {
            "remove" => (existing with { Id = null }, ErrorCode.AppliedShiftCannotBeDeleted),
            "start-time" => (existing with { StartTime = TimeSpan.FromHours(9) }, ErrorCode.AppliedShiftTimeCannotBeChanged),
            "end-time" => (existing with { EndTime = TimeSpan.FromHours(12) }, ErrorCode.AppliedShiftTimeCannotBeChanged),
            "start-date" => (existing with { StartDate = existing.StartDate.AddDays(1) }, ErrorCode.AppliedShiftTimeCannotBeChanged),
            "end-date" => (existing with { EndDate = existing.EndDate.AddDays(1) }, ErrorCode.AppliedShiftTimeCannotBeChanged),
            "days" => (existing with { DaysOfWeek = "[2,4]" }, ErrorCode.AppliedShiftTimeCannotBeChanged),
            "capacity" => (existing with { Vacancies = 1 }, ErrorCode.ShiftVacanciesBelowReservedCount),
            _ => (existing with { Id = 99 }, ErrorCode.JobShiftNotFound)
        };
        if (change == "unknown")
            group.Applications.Clear();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CreateHandler().HandleAsync(command with { RecurringShifts = [input] }));

        Assert.Equal(expected, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_AllowsReducingRecurringCapacityToTheNumberOfActiveReservations()
    {
        var (job, command, existing) = CreateRecurringUpdate();
        var group = Assert.Single(job.RecurringShifts);
        group.Applications =
        [
            CreateApplication(1, ApplicationStatus.Confirmed),
            CreateApplication(2, ApplicationStatus.Offered),
            CreateApplication(3, ApplicationStatus.Offered, DateTime.UtcNow.AddHours(-1)),
            CreateApplication(4, ApplicationStatus.Pending)
        ];
        job.Applications = group.Applications.ToList();
        _jobRepo.JobToReturn = job;

        var result = await CreateHandler().HandleAsync(command with
        {
            CategoryId = 2,
            RecurringShifts = [existing with { Vacancies = 2 }]
        });

        Assert.True(result.IsSuccess);
        Assert.Equal(2, group.Vacancies);
        Assert.Equal(2, job.CategoryId);
    }

    [Fact]
    public async Task HandleAsync_SavesProjectDeadlineVacanciesAndRemoteAddress()
    {
        var job = CreateSampleJob(status: JobStatus.Draft);
        job.JobType = JobType.ProjectDeadline;
        job.JobTimeSlots.Clear();
        _jobRepo.JobToReturn = job;
        var previousLocation = job.Location;
        var deadline = DateTime.UtcNow.AddDays(14);
        var command = CreateValidCommand() with
        {
            JobType = JobType.ProjectDeadline, SalaryType = SalaryType.Project, Salary = 2500000,
            Deadline = deadline, Vacancies = 4, IsRemote = true, Address = "", Latitude = null, Longitude = null,
            Shifts = []
        };

        var result = await CreateHandler().HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal((4, (DateTime?)deadline, SalaryType.Project), (job.Vacancies, job.Deadline, job.SalaryType));
        Assert.True(job.IsRemote);
        Assert.Equal("Làm việc trực tuyến (Online)", job.Address);
        Assert.Same(previousLocation, job.Location);
    }

    // =========================================================================
    // 1. KIỂM THỬ XÁC THỰC NGƯỜI DÙNG (AUTHENTICATION)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenUserIsNotAuthenticated()
    {
        // Arrange
        _currentUser.IsAuthenticated = false;
        var handler = CreateHandler();
        var command = CreateValidCommand();

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_ShouldThrowAppException_WhenUserIdIsEmptyOrWhitespace(string? emptyUserId)
    {
        // Arrange
        _currentUser.UserId = emptyUserId;
        var handler = CreateHandler();
        var command = CreateValidCommand();

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
    }

    // =========================================================================
    // 2. KIỂM THỬ VALIDATE ĐẦU VÀO
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowValidationException_WhenCommandIsInvalid()
    {
        // Arrange
        var handler = CreateHandler();
        var command = CreateValidCommand() with { Title = "" }; // Invalid Title

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
        Assert.True(ex.Errors.ContainsKey("Title"));
    }

    // =========================================================================
    // 3. KIỂM THỬ SỰ TỒN TẠI & QUYỀN SỞ HỮU (404 NOT FOUND & 403 FORBIDDEN)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobNotFound()
    {
        // Arrange
        var handler = CreateHandler();
        var command = CreateValidCommand(jobId: 999);
        _jobRepo.JobToReturn = null;

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.JobNotFound, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobBelongsToDifferentRecruiter()
    {
        // Arrange
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = CreateSampleJob(recruiterId: "recruiter_other");
        var handler = CreateHandler();
        var command = CreateValidCommand();

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.JobForbidden, ex.ErrorCode);
    }

    // =========================================================================
    // 4. KIỂM THỬ TRẠNG THÁI KHÔNG CHO PHÉP SỬA (CLOSED & EXPIRED -> 400 BAD REQUEST)
    // =========================================================================

    [Theory]
    [InlineData(JobStatus.Closed)]
    [InlineData(JobStatus.Expired)]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobIsClosedOrExpired(JobStatus uneditableStatus)
    {
        // Arrange
        _jobRepo.JobToReturn = CreateSampleJob(status: uneditableStatus);
        var handler = CreateHandler();
        var command = CreateValidCommand();

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.JobStatusNotEditable, ex.ErrorCode);
    }

    // =========================================================================
    // 5. KIỂM THỬ CATEGORY & SKILLS TỒN TẠI
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenNewCategoryDoesNotExist()
    {
        // Arrange
        _jobRepo.JobToReturn = CreateSampleJob();
        _jobRepo.ExistingCategoryIds.Clear(); // Không có category 99
        var handler = CreateHandler();
        var command = CreateValidCommand() with { CategoryId = 99 }; // Thay đổi category

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.CategoryNotFound, ex.ErrorCode);
    }

    // =========================================================================
    // 6. KIỂM THỬ DIFFING CA LÀM & BẢO VỆ CA ĐÃ CÓ ỨNG VIÊN (409 CONFLICT)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenDeletingShiftWithApplications()
    {
        // Arrange: Ca Id 1 đã có 1 đơn nộp, request gửi lên bỏ ca này
        var job = CreateSampleJob();
        job.JobTimeSlots.First().Applications.Add(CreateApplication(1, ApplicationStatus.Pending));
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        var command = CreateValidCommand() with
        {
            Shifts = new List<UpdateJobShiftInput>
            {
                // Ca mới thay thế, không còn ca Id 1 nữa
                new() { Id = null, WorkDate = tomorrow, StartTime = new TimeSpan(13, 0, 0), EndTime = new TimeSpan(17, 0, 0), Vacancies = 2 }
            }
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AppliedShiftCannotBeDeleted, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldSuccessfullyDeleteShift_WhenShiftHasNoApplications()
    {
        // Arrange: Ca Id 1 chưa có ai nộp đơn
        var job = CreateSampleJob();
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        var command = CreateValidCommand() with
        {
            // Ca mới thay thế
            Shifts = new List<UpdateJobShiftInput>
            {
                new() { Id = null, WorkDate = tomorrow, StartTime = new TimeSpan(13, 0, 0), EndTime = new TimeSpan(17, 0, 0), Vacancies = 2 }
            }
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.DoesNotContain(job.JobTimeSlots, s => s.Id == 1);
        Assert.Contains(job.JobTimeSlots, s => s.StartTime == new TimeSpan(13, 0, 0));
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenShiftIdDoesNotBelongToJob()
    {
        // Arrange: Request truyền Id ca làm là 999 không thuộc job 100
        _jobRepo.JobToReturn = CreateSampleJob();
        var handler = CreateHandler();
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        var command = CreateValidCommand() with
        {
            Shifts = new List<UpdateJobShiftInput>
            {
                new() { Id = 999, WorkDate = tomorrow, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0), Vacancies = 2 }
            }
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.JobShiftNotFound, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenChangingWorkDateOfShiftWithApplications()
    {
        // Arrange
        var job = CreateSampleJob();
        job.JobTimeSlots.First().Applications.Add(CreateApplication(1, ApplicationStatus.Pending));
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand();
        command.Shifts[0] = command.Shifts[0] with { WorkDate = command.Shifts[0].WorkDate.AddDays(1) }; // Sửa ngày làm

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AppliedShiftTimeCannotBeChanged, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenChangingStartTimeOfShiftWithApplications()
    {
        // Arrange
        var job = CreateSampleJob();
        job.JobTimeSlots.First().Applications.Add(CreateApplication(1, ApplicationStatus.Pending));
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand();
        command.Shifts[0] = command.Shifts[0] with { StartTime = new TimeSpan(9, 0, 0) }; // Sửa giờ bắt đầu

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AppliedShiftTimeCannotBeChanged, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenChangingEndTimeOfShiftWithApplications()
    {
        // Arrange
        var job = CreateSampleJob();
        job.JobTimeSlots.First().Applications.Add(CreateApplication(1, ApplicationStatus.Pending));
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand();
        command.Shifts[0] = command.Shifts[0] with { EndTime = new TimeSpan(12, 0, 0) }; // Sửa giờ kết thúc

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AppliedShiftTimeCannotBeChanged, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenVacanciesReducedBelowReservedCount()
    {
        // Arrange: Ca có 1 Confirmed, 1 Completed và 1 Offered còn hạn (ReservedCount = 3)
        var job = CreateSampleJob();
        var shift = job.JobTimeSlots.First();
        shift.Applications.Add(CreateApplication(1, ApplicationStatus.Confirmed));
        shift.Applications.Add(CreateApplication(2, ApplicationStatus.Completed));
        shift.Applications.Add(CreateApplication(3, ApplicationStatus.Offered, DateTime.UtcNow.AddHours(5)));
        shift.Vacancies = 5;
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand();
        command.Shifts[0] = command.Shifts[0] with { Vacancies = 2 }; // Giảm xuống 2 < 3 (ReservedCount)

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.ShiftVacanciesBelowReservedCount, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldAllowVacanciesUpdate_WhenVacanciesGreaterThanOrEqualToReservedCount()
    {
        // Arrange: Ca có 1 Confirmed, 1 Completed và 1 Offered còn hạn (ReservedCount = 3), cho phép giảm từ 5 xuống 3
        var job = CreateSampleJob();
        var shift = job.JobTimeSlots.First();
        shift.Applications.Add(CreateApplication(1, ApplicationStatus.Confirmed));
        shift.Applications.Add(CreateApplication(2, ApplicationStatus.Completed));
        shift.Applications.Add(CreateApplication(3, ApplicationStatus.Offered, DateTime.UtcNow.AddHours(5)));
        shift.Vacancies = 5;
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand();
        command.Shifts[0] = command.Shifts[0] with { Vacancies = 3 }; // Hợp lệ vì >= ReservedCount (3)

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(3, shift.Vacancies);
    }

    [Fact]
    public async Task HandleAsync_ShouldAllowFullShiftModification_WhenShiftHasNoApplications()
    {
        // Arrange: Ca Id 1 không có đơn nào
        var job = CreateSampleJob();
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand();
        var nextWeek = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));
        command.Shifts[0] = command.Shifts[0] with
        {
            WorkDate = nextWeek,
            StartTime = new TimeSpan(14, 0, 0),
            EndTime = new TimeSpan(18, 0, 0),
            Vacancies = 10
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        var updatedShift = job.JobTimeSlots.First(s => s.Id == 1);
        Assert.Equal(nextWeek, updatedShift.WorkDate);
        Assert.Equal(new TimeSpan(14, 0, 0), updatedShift.StartTime);
        Assert.Equal(new TimeSpan(18, 0, 0), updatedShift.EndTime);
        Assert.Equal(10, updatedShift.Vacancies);
    }

    // =========================================================================
    // 7. KIỂM THỬ BẢO VỆ TIÊU CHÍ AI (UC-50 - 409 CONFLICT)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobHasApplicationsAndCriterionDeleted()
    {
        // Arrange: Job đã có đơn nộp ở cấp job, nhưng request bỏ tiêu chí Id 50
        var job = CreateSampleJob();
        job.Applications.Add(CreateApplication(10, ApplicationStatus.Pending));
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand();
        command.CandidateCriteria.Clear(); // Xóa tiêu chí

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AppliedJobCannotBeModified, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobHasApplicationsAndNewCriterionAdded()
    {
        // Arrange: Job đã có đơn nộp, request cố tình thêm tiêu chí mới (Id == null)
        var job = CreateSampleJob();
        job.Applications.Add(CreateApplication(10, ApplicationStatus.Pending));
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand();
        command.CandidateCriteria.Add(new UpdateJobCriterionInput
        {
            Id = null,
            CriterionName = "TOEIC",
            CriterionValue = ">= 600",
            IsRequired = true
        });

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AppliedJobCannotBeModified, ex.ErrorCode);
    }

    [Theory]
    [InlineData("Độ tuổi", "Năm 2 trở lên", true)] // Thay đổi CriterionName
    [InlineData("Năm sinh viên", "Năm 3 trở lên", true)] // Thay đổi CriterionValue
    [InlineData("Năm sinh viên", "Năm 2 trở lên", false)] // Thay đổi IsRequired
    public async Task HandleAsync_ShouldThrowAppException_WhenJobHasApplicationsAndCriterionContentChanged(
        string newName, string newValue, bool newIsRequired)
    {
        // Arrange: Job đã có đơn nộp
        var job = CreateSampleJob();
        job.Applications.Add(CreateApplication(10, ApplicationStatus.Pending));
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand();
        command.CandidateCriteria[0] = command.CandidateCriteria[0] with
        {
            CriterionName = newName,
            CriterionValue = newValue,
            IsRequired = newIsRequired
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AppliedJobCannotBeModified, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldAllowCriteriaUpdate_WhenJobHasNoApplications()
    {
        // Arrange: Job chưa có ai nộp đơn
        var job = CreateSampleJob();
        job.Applications.Clear();
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            CandidateCriteria = new List<UpdateJobCriterionInput>
            {
                new() { Id = null, CriterionName = "Tiếng Hàn", CriterionValue = "Topik 3", IsRequired = false }
            }
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Single(job.JobCandidateCriteria);
        Assert.Equal("Tiếng Hàn", job.JobCandidateCriteria.First().CriterionName);
    }

    // =========================================================================
    // 8. KIỂM THỬ THAY ĐỔI NỘI DUNG VĂN BẢN VÀ KÍCH HOẠT LẠI AI MODERATION
    // =========================================================================

    [Theory]
    [InlineData("Tiêu đề mới", "Dạy kèm toán cho học sinh lớp 8", "Có kinh nghiệm", "123 Lê Văn Việt, TP Thủ Đức")]
    [InlineData("Gia sư toán cấp 2", "Mô tả mới hoàn toàn", "Có kinh nghiệm", "123 Lê Văn Việt, TP Thủ Đức")]
    [InlineData("Gia sư toán cấp 2", "Dạy kèm toán cho học sinh lớp 8", "Yêu cầu mới", "123 Lê Văn Việt, TP Thủ Đức")]
    [InlineData("Gia sư toán cấp 2", "Dạy kèm toán cho học sinh lớp 8", "Có kinh nghiệm", "456 Đỗ Xuân Hợp, TP Thủ Đức")]
    public async Task HandleAsync_ShouldAnalyzeAndApplyResult_WhenContentChanges(
        string title, string description, string requirements, string address)
    {
        // Arrange
        var job = CreateSampleJob();
        job.AiModerationStatus = JobAiModerationStatus.Approved;
        job.AiConfidenceScore = 90;
        job.ManagerModerationStatus = JobManagerModerationStatus.Approved;
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            Title = title,
            Description = description,
            Requirements = requirements,
            Address = address
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(requirements, job.Requirements);
        Assert.Equal(requirements, result.Value.Requirements);
        Assert.Equal(JobAiModerationStatus.Approved, job.AiModerationStatus);
        Assert.Null(job.AiConfidenceScore);
        Assert.Equal(JobManagerModerationStatus.NotRequired, job.ManagerModerationStatus);
        Assert.Equal(1, _aiClient.Calls);
        Assert.NotNull(job.AiModerationResultJson);
    }

    [Fact]
    public async Task HandleAsync_ShouldSkipAiAndReturnToPending_WhenResubmittingChangesRequestedJob()
    {
        // Arrange
        var job = CreateSampleJob();
        job.AiModerationStatus = JobAiModerationStatus.Flagged;
        job.AiConfidenceScore = 70;
        job.ManagerModerationStatus = JobManagerModerationStatus.ChangesRequested;
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            Title = "Tiêu đề đã chỉnh sửa theo yêu cầu Manager",
            Description = "Mô tả công việc đầy đủ, rõ ràng sau khi chỉnh sửa."
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(0, _aiClient.Calls);
        Assert.Equal(JobManagerModerationStatus.Pending, job.ManagerModerationStatus);
        Assert.Equal(JobAiModerationStatus.Flagged, job.AiModerationStatus);
        Assert.Equal(70, job.AiConfidenceScore);
    }

    [Fact]
    public async Task HandleAsync_ShouldPreserveAiModerationStatus_WhenContentDoesNotChange()
    {
        // Arrange
        var job = CreateSampleJob();
        job.AiModerationStatus = JobAiModerationStatus.Approved;
        job.AiConfidenceScore = 88;
        job.ManagerModerationStatus = JobManagerModerationStatus.Approved;
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand();
        // Giữ nguyên Title, Description, Requirements, Address

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(JobAiModerationStatus.Approved, job.AiModerationStatus);
        Assert.Equal(88, job.AiConfidenceScore);
        Assert.Equal(JobManagerModerationStatus.Approved, job.ManagerModerationStatus);
        Assert.Equal(0, _aiClient.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SalaryOrCriteriaChangesTriggerAnalysisBeforeTransaction(bool changeCriteria)
    {
        var job = CreateSampleJob();
        _jobRepo.JobToReturn = job;
        _aiClient.OnModerate = () => Assert.False(_unitOfWork.TransactionBegun);
        var command = CreateValidCommand();
        if (changeCriteria)
            command.CandidateCriteria[0] = command.CandidateCriteria[0] with { CriterionValue = "Đặt cọc trước khi nhận việc." };
        else
            command = command with { Salary = 160000m };

        await CreateHandler().HandleAsync(command);

        Assert.Equal(1, _aiClient.Calls);
        using var input = JsonDocument.Parse(_aiClient.LastText!);
        Assert.Equal(command.Salary, input.RootElement.GetProperty("salary").GetDecimal());
        Assert.Equal(command.CandidateCriteria[0].CriterionValue,
            input.RootElement.GetProperty("candidateCriteria")[0].GetProperty("criterionValue").GetString());
        Assert.NotNull(job.AiModerationResultJson);
    }

    [Fact]
    public async Task UpdatingDraftDoesNotCallAiAndClearsStaleAnalysis()
    {
        var job = CreateSampleJob(status: JobStatus.Draft);
        job.AiModerationResultJson = "{}";
        _jobRepo.JobToReturn = job;

        await CreateHandler().HandleAsync(CreateValidCommand() with { Title = "Tiêu đề mới" });

        Assert.Equal(0, _aiClient.Calls);
        Assert.Equal(JobAiModerationStatus.Pending, job.AiModerationStatus);
        Assert.Null(job.AiModerationResultJson);
        Assert.Null(job.AiConfidenceScore);
        Assert.Empty(_recruiterRepo.Ledgers);
    }

    [Fact]
    public async Task UpdatedFindingsRequireNewManagerReview()
    {
        var job = CreateSampleJob();
        job.ManagerModerationStatus = JobManagerModerationStatus.Approved;
        _jobRepo.JobToReturn = job;
        _aiClient.Response = new(AiAnalysisStatus.Success,
            [new("SCAM_DEPOSIT", 95m, "Đặt cọc trước khi nhận việc.")], "Yêu cầu đặt cọc.");

        await CreateHandler().HandleAsync(CreateValidCommand() with { Description = "Đặt cọc trước khi nhận việc." });

        Assert.Equal(JobAiModerationStatus.Flagged, job.AiModerationStatus);
        Assert.Equal(JobManagerModerationStatus.Pending, job.ManagerModerationStatus);
        Assert.Equal(95m, job.AiConfidenceScore);
        Assert.NotNull(job.AiModerationResultJson);
    }

    [Fact]
    public async Task HandleAsync_ClearsAiFlaggedHoldAndUnhidesJob_WhenEditedJobPassesAiCleanly()
    {
        var job = CreateSampleJob(status: JobStatus.Open);
        job.AiModerationStatus = JobAiModerationStatus.Flagged;
        job.AiConfidenceScore = 95m;
        job.AiModerationResultJson = """{"Summary":"Ảnh bìa vi phạm cờ bạc."}""";
        job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
        job.IsHidden = true;
        job.FeaturedScore = 0;
        _jobRepo.JobToReturn = job;

        // Even saving without changing text re-runs AI on an already AI-flagged job (e.g. after cover was cleared)
        var result = await CreateHandler().HandleAsync(CreateValidCommand());

        Assert.True(result.IsSuccess);
        Assert.Equal(1, _aiClient.Calls);
        Assert.Equal(JobAiModerationStatus.Approved, job.AiModerationStatus);
        Assert.Equal(JobManagerModerationStatus.NotRequired, job.ManagerModerationStatus);
        Assert.Null(job.AiConfidenceScore);
        Assert.False(job.IsHidden);
        Assert.True(job.FeaturedScore > 0);
        Assert.DoesNotContain("cờ bạc", job.AiModerationResultJson ?? string.Empty);
    }

    [Fact]
    public async Task HandleAsync_HoldsModerationWithoutScanningStaleCover_WhenHasPendingCoverRemovalIsTrue()
    {
        var job = CreateSampleJob(status: JobStatus.Open);
        job.CoverImageUrl = "https://images.example.test/stale-gambling-cover.png";
        job.AiModerationStatus = JobAiModerationStatus.Flagged;
        job.AiConfidenceScore = 95m;
        job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
        job.IsHidden = true;
        _jobRepo.JobToReturn = job;

        var result = await CreateHandler().HandleAsync(CreateValidCommand() with { HasPendingCoverRemoval = true });

        Assert.True(result.IsSuccess);
        Assert.Equal(0, _aiClient.Calls);
        Assert.Equal(JobAiModerationStatus.Pending, job.AiModerationStatus);
        Assert.Equal(JobManagerModerationStatus.Pending, job.ManagerModerationStatus);
        Assert.True(job.IsHidden);
    }

    [Theory]
    [InlineData(AiAnalysisStatus.Blocked)]
    [InlineData(AiAnalysisStatus.Failed)]
    public async Task DraftPublicationWithUnavailableOrBlockedAiRoutesToManagerPendingQueue(AiAnalysisStatus status)
    {
        var job = CreateSampleJob(status: JobStatus.Draft);
        _jobRepo.JobToReturn = job;
        var quota = new RecruiterQuota { RecruiterId = _currentUser.UserId!, NormalPostsRemaining = 3 };
        _recruiterRepo.Quotas[_currentUser.UserId!] = quota;
        _aiClient.Response = new(status, [], "Analysis unavailable.");
        var audit = new FakeUpdateSystemAudit();
        var notifications = new FakeUpdateModerationNotifications();

        var result = await CreateHandler(notifications, audit).HandleAsync(
            CreateValidCommand() with { PublishNow = true });

        Assert.True(result.IsSuccess);
        Assert.True(_unitOfWork.TransactionCommitted);
        Assert.Equal(2, quota.NormalPostsRemaining);
        Assert.Equal(JobStatus.Open, job.Status);
        Assert.Equal(JobManagerModerationStatus.Pending, job.ManagerModerationStatus);
        Assert.True(job.IsHidden);
        Assert.Single(_recruiterRepo.Ledgers);

        if (status == AiAnalysisStatus.Failed)
        {
            Assert.Equal(JobAiModerationStatus.Pending, job.AiModerationStatus);
            var log = Assert.Single(audit.Logs);
            Assert.Equal("AI_MODERATION_FAILED", log.EventType);
            Assert.Equal(SystemLogLevel.Error, log.Level);
            var adminAlert = Assert.Single(notifications.AdminGeminiFailures);
            Assert.Equal("JOB", adminAlert.ContentType);
            Assert.Equal(job.Id, adminAlert.ContentId);
        }
        else
        {
            Assert.Equal(JobAiModerationStatus.Flagged, job.AiModerationStatus);
        }
    }

    private sealed class FakeUpdateSystemAudit : ISystemAudit
    {
        public List<SystemLog> Logs { get; } = [];
        public Task WriteAsync(SystemLog log, CancellationToken cancellationToken = default)
        {
            Logs.Add(log);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeUpdateModerationNotifications : IModerationNotificationService
    {
        public List<(string ContentType, long ContentId, string ErrorCode)> AdminGeminiFailures { get; } = [];
        public Task NotifyManagersPendingJobAsync(long jobId, string jobTitle, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyManagersPendingPostAsync(long postId, string contentSnippet, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyAuthorPostPendingReviewAsync(string authorId, long postId, string contentSnippet, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyRecruiterJobPendingReviewAsync(string recruiterId, long jobId, string jobTitle, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyRecruiterJobModeratedAsync(string recruiterId, long jobId, string jobTitle, string decision, string? note, string? managerId = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyAuthorPostModeratedAsync(string authorId, long postId, string contentSnippet, bool isHidden, string? reason, string? managerId = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyAdminsGeminiFailureAsync(string contentType, long contentId, string contentLabel, string operation, string errorCode, string errorSummary, string? providerDetail, CancellationToken cancellationToken = default)
        {
            AdminGeminiFailures.Add((contentType, contentId, errorCode));
            return Task.CompletedTask;
        }
    }

    // =========================================================================
    // 9. KIỂM THỬ GEOCODING VÀ LOCATION
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldUpdateLocationDirectly_WhenLatitudeAndLongitudeAreProvided()
    {
        // Arrange
        var job = CreateSampleJob();
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            Latitude = 21.0124,
            Longitude = 105.5253
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(job.Location);
        Assert.Equal(21.0124, job.Location.Y); // Vĩ độ = Y
        Assert.Equal(105.5253, job.Location.X); // Kinh độ = X
    }

    [Fact]
    public async Task HandleAsync_ShouldTriggerGeocoding_WhenAddressChangedAndCoordinatesOmitted()
    {
        // Arrange
        var job = CreateSampleJob();
        _jobRepo.JobToReturn = job;
        _locationService.GeocodeResult = (Latitude: 10.7769, Longitude: 106.7009);

        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            Latitude = null,
            Longitude = null,
            Address = "Bến Nghé, Quận 1, TP.HCM" // Đổi địa chỉ
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(job.Location);
        Assert.Equal(10.7769, job.Location.Y);
        Assert.Equal(106.7009, job.Location.X);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenGeocodingFailsOnAddressChange()
    {
        // Arrange
        var job = CreateSampleJob();
        _jobRepo.JobToReturn = job;
        _locationService.GeocodeResult = null; // Geocode thất bại

        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            Latitude = null,
            Longitude = null,
            Address = "Địa chỉ ma không xác định"
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.GeocodingFailed, ex.ErrorCode);
    }

    // =========================================================================
    // 10. KIỂM THỬ XUẤT BẢN TỪ DRAFT SANG OPEN VÀ QUẢN LÝ QUOTA
    // =========================================================================

    [Fact]
    public async Task PublishingDraft_RequiresRecruiterContactBeforeChangingStatus()
    {
        var job = CreateSampleJob(status: JobStatus.Draft);
        _jobRepo.JobToReturn = job;
        _recruiterRepo.ContactEmail = null;

        var error = await Assert.ThrowsAsync<AppException>(() =>
            CreateHandler().HandleAsync(CreateValidCommand() with { PublishNow = true }));

        Assert.Same(ErrorCode.RecruiterContactMethodRequired, error.ErrorCode);
        Assert.Equal(JobStatus.Draft, job.Status);
        Assert.Empty(_recruiterRepo.Ledgers);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenPublishingNormalJobWithoutQuota()
    {
        // Arrange
        var job = CreateSampleJob(status: JobStatus.Draft);
        _jobRepo.JobToReturn = job;
        _recruiterRepo.Quotas[_currentUser.UserId!] = new RecruiterQuota
        {
            RecruiterId = _currentUser.UserId!,
            NormalPostsRemaining = 0 // Hết quota
        };

        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            PublishNow = true,
            Urgent = false
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.InsufficientNormalQuota, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenPublishingUrgentJobWithoutQuota()
    {
        // Arrange
        var job = CreateSampleJob(status: JobStatus.Draft);
        _jobRepo.JobToReturn = job;
        _recruiterRepo.Quotas[_currentUser.UserId!] = new RecruiterQuota
        {
            RecruiterId = _currentUser.UserId!,
            UrgentPostsRemaining = 0 // Hết quota
        };

        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            PublishNow = true,
            Urgent = true
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.InsufficientUrgentQuota, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldDeductNormalQuotaAndRecordLedger_WhenPublishingNormalJobFromDraft()
    {
        // Arrange
        var job = CreateSampleJob(status: JobStatus.Draft);
        _jobRepo.JobToReturn = job;
        _recruiterRepo.Quotas[_currentUser.UserId!] = new RecruiterQuota
        {
            RecruiterId = _currentUser.UserId!,
            NormalPostsRemaining = 3
        };

        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            PublishNow = true,
            Urgent = false
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(JobStatus.Open, job.Status);
        Assert.Equal(2, _recruiterRepo.Quotas[_currentUser.UserId!].NormalPostsRemaining);
        Assert.Single(_recruiterRepo.Ledgers);
        var ledger = _recruiterRepo.Ledgers.First();
        Assert.Equal(RecruiterQuotaLedgerQuotaType.Normal, ledger.QuotaType);
        Assert.Equal(-1, ledger.QuantityChange);
        Assert.Equal(RecruiterQuotaLedgerReason.JobPosted, ledger.Reason);
    }

    [Fact]
    public async Task HandleAsync_ShouldDeductUrgentQuotaAndRecordLedger_WhenPublishingUrgentJobFromDraft()
    {
        // Arrange
        var job = CreateSampleJob(status: JobStatus.Draft);
        _jobRepo.JobToReturn = job;
        _recruiterRepo.Quotas[_currentUser.UserId!] = new RecruiterQuota
        {
            RecruiterId = _currentUser.UserId!,
            UrgentPostsRemaining = 2
        };

        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            PublishNow = true,
            Urgent = true
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(JobStatus.Open, job.Status);
        Assert.True(job.Urgent);
        Assert.Equal(1, _recruiterRepo.Quotas[_currentUser.UserId!].UrgentPostsRemaining);
        Assert.Single(_recruiterRepo.Ledgers);
        var ledger = _recruiterRepo.Ledgers.First();
        Assert.Equal(RecruiterQuotaLedgerQuotaType.Urgent, ledger.QuotaType);
    }

    [Fact]
    public async Task HandleAsync_ShouldAllowTogglingUrgent_WhenJobRemainsInDraft()
    {
        // Arrange: Job vẫn lưu Draft, không xuất bản
        var job = CreateSampleJob(status: JobStatus.Draft);
        job.Urgent = false;
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            PublishNow = false,
            Urgent = true
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(JobStatus.Draft, job.Status);
        Assert.True(job.Urgent); // Đổi thành công sang Urgent mà không trừ quota
        Assert.Empty(_recruiterRepo.Ledgers);
    }

    [Fact]
    public async Task HandleAsync_ShouldCommitTransaction_WhenExecutionSucceeds()
    {
        // Arrange
        _jobRepo.JobToReturn = CreateSampleJob();
        var handler = CreateHandler();
        var command = CreateValidCommand();

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(_unitOfWork.TransactionBegun);
        Assert.True(_unitOfWork.TransactionCommitted);
        Assert.False(_unitOfWork.TransactionRolledBack);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppliedJobCannotBeModified_WhenOpenJobHasApplications()
    {
        // Arrange
        var job = CreateSampleJob(status: JobStatus.Open);
        job.Applications.Add(CreateApplication(1, ApplicationStatus.Pending));
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand() with { Title = "Tiêu đề mới sau khi có ứng viên" };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.AppliedJobCannotBeModified, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldAllowUpdate_WhenOpenJobHasApplicationsAndChangesRequested()
    {
        // Arrange
        var job = CreateSampleJob(status: JobStatus.Open);
        job.ManagerModerationStatus = JobManagerModerationStatus.ChangesRequested;
        job.Applications.Add(CreateApplication(1, ApplicationStatus.Pending, jobSeekerId: "seeker_pending"));
        job.Applications.Add(CreateApplication(2, ApplicationStatus.Confirmed, jobSeekerId: "seeker_confirmed"));
        job.Applications.Add(CreateApplication(3, ApplicationStatus.Confirmed, jobSeekerId: "seeker_confirmed")); // duplicate seeker -> 1 notification
        job.Applications.Add(CreateApplication(4, ApplicationStatus.Rejected, jobSeekerId: "seeker_rejected"));
        job.Applications.Add(CreateApplication(5, ApplicationStatus.Withdrawn, jobSeekerId: "seeker_withdrawn"));
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            Title = "Tiêu đề đã sửa theo yêu cầu kiểm duyệt"
        };
        job.ExpiredAtUtc = command.ExpiredAtUtc;

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("Tiêu đề đã sửa theo yêu cầu kiểm duyệt", job.Title);
        Assert.Equal(JobManagerModerationStatus.Pending, job.ManagerModerationStatus);
        Assert.Equal(2, _outboxRepo.Added.Count);
        Assert.All(_outboxRepo.Added, item =>
        {
            Assert.Equal("JOB_POSTING_UPDATED", item.Notification.NotificationType);
            Assert.Equal("JOB_POSTING_UPDATED", item.Outbox.EventType);
        });
        Assert.Contains(_outboxRepo.Added, item => item.Notification.UserId == "seeker_pending");
        Assert.Contains(_outboxRepo.Added, item => item.Notification.UserId == "seeker_confirmed");
    }

    [Theory]
    [InlineData("Salary")]
    [InlineData("Address")]
    [InlineData("IsRemote")]
    [InlineData("CategoryId")]
    [InlineData("ExpiredAtUtc")]
    [InlineData("AddShift")]
    public async Task HandleAsync_ShouldThrowAppliedJobCoreTermsCannotBeModified_WhenChangesRequestedWithApplicationsModifiesCoreTerms(string field)
    {
        // Arrange
        var job = CreateSampleJob(status: JobStatus.Open);
        job.ManagerModerationStatus = JobManagerModerationStatus.ChangesRequested;
        job.Applications.Add(CreateApplication(1, ApplicationStatus.Pending, jobSeekerId: "seeker_1"));
        _jobRepo.JobToReturn = job;

        var command = CreateValidCommand() with
        {
            Title = "Tiêu đề mới"
        };
        job.ExpiredAtUtc = command.ExpiredAtUtc;

        command = field switch
        {
            "Salary" => command with { Salary = 90000 },
            "Address" => command with { Address = "999 Đường Khác, Quận 1" },
            "IsRemote" => command with { IsRemote = true },
            "CategoryId" => command with { CategoryId = 2 },
            "ExpiredAtUtc" => command with { ExpiredAtUtc = job.ExpiredAtUtc!.Value.AddHours(1) },
            "AddShift" => command with
            {
                Shifts =
                [
                    .. command.Shifts,
                    new UpdateJobShiftInput
                    {
                        WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
                        StartTime = new TimeSpan(13, 0, 0),
                        EndTime = new TimeSpan(17, 0, 0),
                        Vacancies = 1
                    }
                ]
            },
            _ => command
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => CreateHandler().HandleAsync(command));
        Assert.Equal(ErrorCode.AppliedJobCoreTermsCannotBeModified, ex.ErrorCode);
        Assert.Empty(_outboxRepo.Added);
    }

    [Fact]
    public async Task HandleAsync_ShouldNotEnqueueNotifications_WhenChangesRequestedWithApplicationsDoesNotChangeTextContent()
    {
        // Arrange
        var job = CreateSampleJob(status: JobStatus.Open);
        job.ManagerModerationStatus = JobManagerModerationStatus.ChangesRequested;
        job.Applications.Add(CreateApplication(1, ApplicationStatus.Pending, jobSeekerId: "seeker_1"));
        _jobRepo.JobToReturn = job;

        var command = CreateValidCommand();
        job.ExpiredAtUtc = command.ExpiredAtUtc;

        // Act
        var result = await CreateHandler().HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(_outboxRepo.Added);
    }

    [Fact]
    public async Task HandleAsync_ShouldAllowCoreTermChanges_WhenChangesRequestedAndNoApplications()
    {
        // Arrange
        var job = CreateSampleJob(status: JobStatus.Open);
        job.ManagerModerationStatus = JobManagerModerationStatus.ChangesRequested;
        _jobRepo.JobToReturn = job;

        var command = CreateValidCommand() with
        {
            Salary = 220000,
            Address = "456 Võ Văn Ngân, TP Thủ Đức",
            ExpiredAtUtc = DateTime.UtcNow.AddHours(8)
        };

        // Act
        var result = await CreateHandler().HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(220000, job.Salary);
        Assert.Equal("456 Võ Văn Ngân, TP Thủ Đức", job.Address);
        Assert.Equal(JobManagerModerationStatus.Pending, job.ManagerModerationStatus);
        Assert.Empty(_outboxRepo.Added);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowValidationException_WhenExpiredAtExceedsMaxJobLifetimeDays()
    {
        // Arrange
        var job = CreateSampleJob(status: JobStatus.Open);
        job.CreatedAtUtc = DateTime.UtcNow.AddDays(-10);
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            ExpiredAtUtc = job.CreatedAtUtc.AddDays(CampusJob.Application.Features.Jobs.JobPostingValidationRules.MaxJobLifetimeDays + 1)
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<CampusJob.Application.Common.Exceptions.ValidationException>(() => handler.HandleAsync(command));
        Assert.True(ex.Errors.ContainsKey("ExpiredAtUtc"));
    }

    [Fact]
    public async Task HandleAsync_ShouldAllowJobTypeChangeAndClearOldShifts_WhenJobIsDraft()
    {
        // Arrange
        var job = CreateSampleJob(status: JobStatus.Draft);
        job.JobType = JobType.SpecificShift;
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            JobType = JobType.ProjectDeadline,
            SalaryType = SalaryType.Project,
            Vacancies = 5,
            ExpiredAtUtc = DateTime.UtcNow.AddDays(5),
            Deadline = DateTime.UtcNow.AddDays(10),
            Shifts = new List<UpdateJobShiftInput>(),
            RecurringShifts = new List<UpdateRecurringShiftInput>()
        };

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(JobType.ProjectDeadline, job.JobType);
        Assert.Empty(job.JobTimeSlots);
        Assert.Equal(5, job.Vacancies);
    }

    [Fact]
    public async Task HandleAsync_WhenEditingSalaryWithUnchangedLocationOrigin_ShouldPreserveLocationSourceAndAreaMetadata()
    {
        // Arrange
        var confirmedAt = new DateTime(2026, 11, 20, 9, 30, 0, DateTimeKind.Utc);
        var job = CreateSampleJob(status: JobStatus.Open);
        job.Location = new Point(105.7832, 21.0368) { SRID = 4326 };
        job.Address = "Số 241 Xuân Thủy, Cầu Giấy, Hà Nội";
        job.LocationSource = JobLocationSource.RecruiterConfirmedPin;
        job.LocationConfirmedAtUtc = confirmedAt;
        job.ProvinceCode = "01";
        job.WardCode = "00166";
        job.LegacyDistrictCode = "005";
        job.AreaResolvedBy = JobAreaResolutionSource.Manual;
        _jobRepo.JobToReturn = job;

        var command = CreateValidCommand() with
        {
            Address = "Số 241 Xuân Thủy, Cầu Giấy, Hà Nội",
            Latitude = 21.0368,
            Longitude = 105.7832,
            LocationOrigin = JobLocationOrigin.Unchanged,
            Salary = 34000m,
            SalaryType = SalaryType.Hourly
        };

        // Act
        var result = await CreateHandler().HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(34000m, job.Salary);
        Assert.Equal(JobLocationSource.RecruiterConfirmedPin, job.LocationSource);
        Assert.Equal(confirmedAt, job.LocationConfirmedAtUtc);
        Assert.Equal("01", job.ProvinceCode);
        Assert.Equal("00166", job.WardCode);
        Assert.Equal("005", job.LegacyDistrictCode);
        Assert.Equal(JobAreaResolutionSource.Manual, job.AreaResolvedBy);
        Assert.Equal(JobLocationSource.RecruiterConfirmedPin, result.Value!.LocationSource);
    }

    [Fact]
    public async Task HandleAsync_WhenAddressChangesToAnotherDistrictWithStaleCoords_ShouldIgnoreStaleCoordsAndRegeocodeNewAddress()
    {
        // P1-1: Đổi địa chỉ từ Cầu Giấy sang Đống Đa nhưng request vẫn mang cặp tọa độ cũ ở Cầu Giấy
        // kèm LocationOrigin = GeocodedAddress -> Backend BẮT BUỘC vô hiệu hóa tọa độ cũ và geocode lại Đống Đa!
        var job = CreateSampleJob(status: JobStatus.Open);
        job.Location = new Point(105.7832, 21.0368) { SRID = 4326 }; // Cầu Giấy cũ
        job.Address = "Số 241 Xuân Thủy, Cầu Giấy, Hà Nội";
        job.LocationSource = JobLocationSource.RecruiterConfirmedPin;
        job.LocationConfirmedAtUtc = new DateTime(2026, 11, 20, 9, 0, 0, DateTimeKind.Utc);
        job.ProvinceCode = "01";
        job.WardCode = "00166";
        job.LegacyDistrictCode = "005";
        _jobRepo.JobToReturn = job;

        _locationService.DetailedResult = new CampusJob.Application.Features.Locations.DTOs.GeocodeResultDto(
            Latitude: 21.0091,
            Longitude: 105.8286,
            InputAddress: "12 Chùa Bộc, Đống Đa, Hà Nội",
            FormattedAddress: "12 Chùa Bộc, Đống Đa, Hà Nội",
            IsFallback: false);

        var command = CreateValidCommand() with
        {
            Address = "12 Chùa Bộc, Đống Đa, Hà Nội",
            Latitude = 21.0368,   // Tọa độ cũ của Cầu Giấy
            Longitude = 105.7832, // Tọa độ cũ của Cầu Giấy
            LocationOrigin = JobLocationOrigin.GeocodedAddress
        };

        var result = await CreateHandler().HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal("12 Chùa Bộc, Đống Đa, Hà Nội", _locationService.LastGeocodedAddress);
        Assert.InRange(job.Location.Y, 21.0090, 21.0092);
        Assert.InRange(job.Location.X, 105.8285, 105.8287);
        Assert.Equal(JobLocationSource.GeocodedAddress, job.LocationSource);
        Assert.Null(job.LocationConfirmedAtUtc);
    }

    [Fact]
    public async Task HandleAsync_WhenAddressChangesAndRegeocodeReturnsFallback_ShouldMarkFallbackAndClearStaleAreaCodes()
    {
        var job = CreateSampleJob(status: JobStatus.Open);
        job.Location = new Point(105.7832, 21.0368) { SRID = 4326 };
        job.Address = "Số 241 Xuân Thủy, Cầu Giấy, Hà Nội";
        job.LocationSource = JobLocationSource.RecruiterConfirmedPin;
        job.ProvinceCode = "01";
        job.WardCode = "00166";
        job.LegacyDistrictCode = "005";
        _jobRepo.JobToReturn = job;

        _locationService.DetailedResult = new CampusJob.Application.Features.Locations.DTOs.GeocodeResultDto(
            Latitude: 10.77099,
            Longitude: 106.68111,
            InputAddress: "12 Chùa Bộc, Đống Đa, Hà Nội",
            FormattedAddress: "Fallback HCMC",
            IsFallback: true);

        var command = CreateValidCommand() with
        {
            Address = "12 Chùa Bộc, Đống Đa, Hà Nội",
            Latitude = 21.0368,
            Longitude = 105.7832,
            LocationOrigin = JobLocationOrigin.GeocodedAddress
        };

        var result = await CreateHandler().HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(JobLocationSource.FallbackCoordinate, job.LocationSource);
        Assert.Null(job.ProvinceCode);
        Assert.Null(job.WardCode);
        Assert.Null(job.LegacyDistrictCode);
        Assert.Equal(JobAreaResolutionSource.Unresolved, job.AreaResolvedBy);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowJobStatusNotEditable_WhenOpenJobExpiredByTime()
    {
        // Arrange: Tin OPEN đã quá hạn ExpiredAtUtc nhưng background worker chưa kịp chuyển trạng thái Expired
        var job = CreateSampleJob(status: JobStatus.Open);
        job.ExpiredAtUtc = DateTime.UtcNow.AddMinutes(-10);
        _jobRepo.JobToReturn = job;

        var command = CreateValidCommand() with
        {
            ExpiredAtUtc = DateTime.UtcNow.AddDays(5)
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => CreateHandler().HandleAsync(command));
        Assert.Equal(ErrorCode.JobStatusNotEditable, ex.ErrorCode);
        Assert.False(_unitOfWork.TransactionCommitted);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppliedJobCannotBeModified_WhenApplicationArrivesConcurrentlyDuringModeration()
    {
        // Arrange: Lúc đọc ban đầu chưa có đơn, nhưng trong lúc chờ AI moderation thì ứng viên vừa nộp đơn
        var job = CreateSampleJob(status: JobStatus.Open);
        _jobRepo.JobToReturn = job;
        _jobRepo.HasApplicationsForUpdate = true;

        var command = CreateValidCommand() with { Title = "Tiêu đề mới khi bị race condition" };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => CreateHandler().HandleAsync(command));
        Assert.Equal(ErrorCode.AppliedJobCannotBeModified, ex.ErrorCode);
        Assert.False(_unitOfWork.TransactionCommitted);
        Assert.True(_unitOfWork.TransactionRolledBack);
    }

    // =========================================================================
    // FAKE TEST DOUBLES (ĐẶT Ở CUỐI FILE)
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
        public Task ValidateShiftChangesForUpdateAsync(Job job, DateTime nowUtc, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public bool HasApplicationsForUpdate { get; set; }
        public Task<bool> HasApplicationsForJobForUpdateAsync(long jobId, CancellationToken cancellationToken = default) => Task.FromResult(HasApplicationsForUpdate);
        public Job? JobToReturn { get; set; }
        public readonly HashSet<int> ExistingCategoryIds = new() { 1, 2, 3 };

        public Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(JobToReturn);
        }

        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult(JobToReturn);
        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> CategoryExistsAsync(int categoryId, CancellationToken cancellationToken = default) => Task.FromResult(ExistingCategoryIds.Contains(categoryId));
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

    private sealed class FakeRecruiterRepository : IRecruiterRepository
    {
        public readonly Dictionary<string, RecruiterQuota> Quotas = new();
        public readonly List<RecruiterQuotaLedger> Ledgers = new();

        public string? ContactEmail { get; set; } = "recruiting@example.test";
        public string CompanyName { get; set; } = "Campus Test Store";
        public string? CompanyAddress { get; set; } = "144 Xuân Thủy, Cầu Giấy, Hà Nội";
        public string? Description { get; set; } = "Cửa hàng tuyển sinh viên bán thời gian.";

        public Task<Recruiter?> GetByIdAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Recruiter?>(new Recruiter
            {
                Id = id,
                ContactEmail = ContactEmail,
                CompanyName = CompanyName,
                CompanyAddress = CompanyAddress,
                Description = Description,
            });
        public Task<bool> ExistsAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<RecruiterQuota?> GetQuotaByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
        {
            Quotas.TryGetValue(recruiterId, out var quota);
            return Task.FromResult(quota);
        }

        public Task AddQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default)
        {
            Quotas[quota.RecruiterId] = quota;
            return Task.CompletedTask;
        }

        public Task UpdateQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default)
        {
            Quotas[quota.RecruiterId] = quota;
            return Task.CompletedTask;
        }

        public Task AddQuotaLedgerAsync(RecruiterQuotaLedger ledger, CancellationToken cancellationToken = default)
        {
            Ledgers.Add(ledger);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<RecruiterQuotaLedger>> GetQuotaLedgersByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<RecruiterQuotaLedger>>(Ledgers);
        }

        public Task<PaymentEvent?> GetPaymentEventByProviderIdAsync(string providerEventId, CancellationToken cancellationToken = default) => Task.FromResult<PaymentEvent?>(null);
        public Task AddPaymentEventAsync(PaymentEvent paymentEvent, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeLocationService : ILocationService
    {
        public (double Latitude, double Longitude)? GeocodeResult { get; set; } = (Latitude: 10.8412, Longitude: 106.8099);
        public CampusJob.Application.Features.Locations.DTOs.GeocodeResultDto? DetailedResult { get; set; }
        public string? LastGeocodedAddress { get; private set; }

        public Task<(double Latitude, double Longitude)?> GeocodeAddressAsync(string address, CancellationToken cancellationToken = default)
        {
            LastGeocodedAddress = address;
            return Task.FromResult(GeocodeResult);
        }

        public Task<CampusJob.Application.Features.Locations.DTOs.GeocodeResultDto?> GeocodeAddressDetailedAsync(
            string address,
            CancellationToken cancellationToken = default)
        {
            LastGeocodedAddress = address;
            if (DetailedResult is not null)
                return Task.FromResult<CampusJob.Application.Features.Locations.DTOs.GeocodeResultDto?>(DetailedResult);
            return Task.FromResult<CampusJob.Application.Features.Locations.DTOs.GeocodeResultDto?>(null);
        }

        public Task<double> CalculateDistanceKmAsync(double lat1, double lon1, double lat2, double lon2, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(1.5);
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public bool TransactionBegun { get; private set; }
        public bool TransactionCommitted { get; private set; }
        public bool TransactionRolledBack { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default)
        {
            TransactionBegun = true;
            return Task.CompletedTask;
        }

        public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        {
            TransactionCommitted = true;
            return Task.CompletedTask;
        }

        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        {
            TransactionRolledBack = true;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeNotificationOutboxRepository : INotificationOutboxRepository
    {
        public List<(Notification Notification, NotificationOutbox Outbox)> Added { get; } = new();

        public Task<bool> AddAsync(Notification notification, NotificationOutbox outbox, CancellationToken cancellationToken = default)
        {
            CampusJob.Application.Features.Notifications.NotificationOutboxEvent.Bind(notification, outbox);
            Added.Add((notification, outbox));
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<long>> GetDispatchCandidateIdsAsync(DateTime nowUtc, int batchSize, long afterId = 0, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<long>>(Array.Empty<long>());

        public Task<NotificationOutbox?> GetForUpdateAsync(long id, bool skipLocked, CancellationToken cancellationToken = default) =>
            Task.FromResult<NotificationOutbox?>(null);

        public Task<Notification?> GetNotificationForDispatchAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Notification?>(null);
    }
}
