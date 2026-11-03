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
    private readonly UpdateJobPostingValidator _validator = new();
    private readonly JobAiClientStub _aiClient = new();

    private UpdateJobPostingHandler CreateHandler()
    {
        return new UpdateJobPostingHandler(
            _currentUser,
            _jobRepo,
            _recruiterRepo,
            _locationService,
            _unitOfWork,
            _validator,
            new AnalyzeJobHandler(_aiClient, new()));
    }

    private static ApplicationEntity CreateApplication(long id, ApplicationStatus status, DateTime? offerExpiresAtUtc = null)
    {
        var app = new ApplicationEntity
        {
            Id = id,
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
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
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
            JobRequiredSkills = new List<JobRequiredSkill>
            {
                new() { JobId = 100, SkillId = 10, MinimumLevel = ProficiencyLevel.Intermediate }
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
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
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
            ExpiredAtUtc = DateTime.UtcNow.AddDays(10),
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
            RequiredSkills = new List<UpdateJobSkillInput>
            {
                new() { SkillId = 10, MinimumLevel = ProficiencyLevel.Intermediate }
            },
            CandidateCriteria = new List<UpdateJobCriterionInput>
            {
                new() { Id = 50, CriterionName = "Năm sinh viên", CriterionValue = "Năm 2 trở lên", IsRequired = true }
            }
        };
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

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenRequiredSkillDoesNotExist()
    {
        // Arrange
        _jobRepo.JobToReturn = CreateSampleJob();
        _jobRepo.ExistingSkillIds.Clear(); // Không có skill nào tồn tại
        var handler = CreateHandler();
        var command = CreateValidCommand() with
        {
            RequiredSkills = new List<UpdateJobSkillInput>
            {
                new() { SkillId = 999, MinimumLevel = ProficiencyLevel.Advanced }
            }
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.SkillNotFound, ex.ErrorCode);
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
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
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
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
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
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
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
        Assert.Equal(ErrorCode.AppliedJobCriteriaCannotBeModified, ex.ErrorCode);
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
        Assert.Equal(ErrorCode.AppliedJobCriteriaCannotBeModified, ex.ErrorCode);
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
        Assert.Equal(ErrorCode.AppliedJobCriteriaCannotBeModified, ex.ErrorCode);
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
        job.ManagerModerationStatus = JobManagerModerationStatus.ChangesRequested;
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
        Assert.Equal(JobAiModerationStatus.Approved, job.AiModerationStatus);
        Assert.Null(job.AiConfidenceScore);
        Assert.Equal(JobManagerModerationStatus.NotRequired, job.ManagerModerationStatus);
        Assert.Equal(1, _aiClient.Calls);
        Assert.NotNull(job.AiModerationResultJson);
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

    [Theory]
    [InlineData(AiAnalysisStatus.Blocked)]
    [InlineData(AiAnalysisStatus.Failed)]
    public async Task FailedDraftPublicationDoesNotBeginTransactionOrConsumeQuota(AiAnalysisStatus status)
    {
        var job = CreateSampleJob(status: JobStatus.Draft);
        _jobRepo.JobToReturn = job;
        var quota = new RecruiterQuota { RecruiterId = _currentUser.UserId!, NormalPostsRemaining = 3 };
        _recruiterRepo.Quotas[_currentUser.UserId!] = quota;
        _aiClient.Response = new(status, [], "Analysis unavailable.");

        var exception = await Assert.ThrowsAsync<AppException>(() => CreateHandler().HandleAsync(
            CreateValidCommand() with { PublishNow = true }));

        Assert.Same(ErrorCode.AiModerationUnavailable, exception.ErrorCode);
        Assert.False(_unitOfWork.TransactionBegun);
        Assert.False(_unitOfWork.TransactionCommitted);
        Assert.Equal(3, quota.NormalPostsRemaining);
        Assert.Equal(JobStatus.Draft, job.Status);
        Assert.Empty(_recruiterRepo.Ledgers);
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
        public Job? JobToReturn { get; set; }
        public readonly HashSet<int> ExistingCategoryIds = new() { 1, 2, 3 };
        public readonly HashSet<long> ExistingSkillIds = new() { 1, 10, 20 };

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
        public Task<bool> AllSkillsExistAsync(IReadOnlyCollection<long> skillIds, CancellationToken cancellationToken = default) => Task.FromResult(skillIds.All(id => ExistingSkillIds.Contains(id)));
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

        public Task<Recruiter?> GetByIdAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult<Recruiter?>(null);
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

        public Task<(double Latitude, double Longitude)?> GeocodeAddressAsync(string address, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(GeocodeResult);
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
}
