using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterCandidateDetail;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class GetRecruiterCandidateDetailHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobRepository _jobRepo = new();
    private readonly FakeApplicationRepository _appRepo = new();
    private readonly CandidateScoringSettingsRepositoryStub _scoringSettingsRepository = new();

    [Theory]
    [InlineData(JobType.RecurringParttime)]
    [InlineData(JobType.ProjectDeadline)]
    public async Task HandleAsync_MapsCandidateDetailForNonSpecificJobs(JobType jobType)
    {
        var deadline = new DateTime(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc);
        var job = CreateSampleJob();
        job.JobType = jobType;
        job.Vacancies = 4;
        job.Deadline = jobType == JobType.ProjectDeadline ? deadline : null;
        job.IsRemote = true;
        _jobRepo.JobToReturn = job;
        var application = CreateSampleApplication(status: ApplicationStatus.Confirmed);
        application.Job = job;
        application.JobTimeSlotId = null;
        application.JobTimeSlot = null;
        job.Applications = [application, CreateAppWithStatus(2, ApplicationStatus.Offered, DateTime.UtcNow.AddHours(1))];
        if (jobType == JobType.RecurringParttime)
        {
            application.JobRecurringShift = new JobRecurringShift
            {
                Id = 22, ShiftName = "Ca tối", DaysOfWeek = "[2,4]", StartDate = new DateOnly(2026, 11, 30),
                EndDate = new DateOnly(2026, 12, 20), StartTime = TimeSpan.FromHours(22),
                EndTime = TimeSpan.FromHours(2), Vacancies = 3, Applications = job.Applications
            };
            application.JobRecurringShiftId = application.JobRecurringShift.Id;
        }
        _appRepo.CandidateDetailToReturn = application;

        var result = await CreateHandler().HandleAsync(new GetRecruiterCandidateDetailQuery(job.Id, application.Id));

        Assert.True(result.IsSuccess);
        var detail = result.Value;
        Assert.Equal(jobType, detail.JobType);
        Assert.Equal(job.Deadline, detail.Deadline);
        Assert.True(detail.IsRemote);
        Assert.Null(detail.JobTimeSlotId);
        Assert.Equal(application.JobRecurringShiftId, detail.JobRecurringShiftId);
        Assert.Equal(application.JobRecurringShift?.EndDate, detail.RecurringEndDate);
        Assert.Equal(jobType == JobType.ProjectDeadline ? DateOnly.FromDateTime(deadline) : new DateOnly(2026, 11, 30), detail.WorkDate);
        Assert.Equal(jobType == JobType.RecurringParttime ? new DateTime(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc) : (DateTime?)null,
            detail.WorkStartsAtUtc);
        Assert.Equal(jobType == JobType.RecurringParttime ? new DateTime(2026, 12, 17, 19, 0, 0, DateTimeKind.Utc) : (DateTime?)null,
            detail.WorkEndsAtUtc);
        Assert.Equal((jobType == JobType.ProjectDeadline ? 4 : 3, 1, 1),
            (detail.ShiftVacancies, detail.ShiftConfirmedCount, detail.ShiftActiveOfferedCount));
    }

    private GetRecruiterCandidateDetailHandler CreateHandler()
    {
        return new GetRecruiterCandidateDetailHandler(_currentUser, _jobRepo, _appRepo, _scoringSettingsRepository);
    }

    private static Job CreateSampleJob(string recruiterId = "recruiter_test_1", long jobId = 100)
    {
        return new Job
        {
            Id = jobId,
            RecruiterId = recruiterId,
            Title = "Nhân viên Barista",
            JobTimeSlots = new List<JobTimeSlot>(),
            JobCandidateCriteria = new List<JobCandidateCriterion>()
        };
    }

    private static ApplicationEntity CreateAppWithStatus(long id, ApplicationStatus status, DateTime? offerExpiresAtUtc = null)
    {
        var app = new ApplicationEntity { Id = id, OfferExpiresAtUtc = offerExpiresAtUtc };
        if (status != ApplicationStatus.Pending)
        {
            app.MoveToTestStatus(status);
        }
        return app;
    }

    private static ApplicationEntity CreateSampleApplication(
        long id = 1,
        long jobId = 100,
        long timeSlotId = 10,
        string seekerId = "seeker_test_1",
        ApplicationStatus status = ApplicationStatus.Offered)
    {
        var app = new ApplicationEntity
        {
            Id = id,
            JobId = jobId,
            JobTimeSlotId = timeSlotId,
            JobSeekerId = seekerId,
            StatusReason = "Ứng viên có kỹ năng phù hợp",
            CoverLetter = "Tôi có kinh nghiệm làm việc 1 năm",
            CvSnapshotUrl = "https://storage.test/cv1.pdf",
            AppliedAtUtc = DateTime.UtcNow.AddDays(-2),
            OfferedAtUtc = DateTime.UtcNow.AddHours(-1),
            OfferExpiresAtUtc = DateTime.UtcNow.AddHours(11),
            RespondedAtUtc = null,
            ConfirmedAtUtc = null,
            CompletedAtUtc = null,
            Job = new Job
            {
                Id = jobId,
                RecruiterId = "recruiter_test_1",
                Title = "Nhân viên Barista",
                JobCandidateCriteria = new List<JobCandidateCriterion>
                {
                    new() { Id = 1, JobId = jobId, CriterionName = "Tiếng Anh", CriterionValue = "Giao tiếp", IsRequired = true },
                    new() { Id = 2, JobId = jobId, CriterionName = "Kinh nghiệm", CriterionValue = ">= 6 tháng", IsRequired = false }
                }
            },
            JobTimeSlot = new JobTimeSlot
            {
                Id = timeSlotId,
                JobId = jobId,
                WorkDate = new DateOnly(2026, 11, 1),
                StartTime = new TimeSpan(8, 0, 0),
                EndTime = new TimeSpan(12, 0, 0),
                Vacancies = 5,
                Applications = new List<ApplicationEntity>()
            },
            JobSeeker = new JobSeeker
            {
                Id = seekerId,
                Address = "123 Lê Văn Việt, TP Thủ Đức",
                SelfIntroduction = "Tôi là người chăm chỉ và có trách nhiệm",
                ProfileVisibility = ProfileVisibility.Public,
                User = new User
                {
                    Id = seekerId,
                    FullName = "Nguyễn Văn A",
                    Username = "nguyenvana",
                    Email = "vana@test.com",
                    PhoneNumber = "0901234567",
                    Gender = Gender.Male,
                    DateOfBirth = new DateOnly(2003, 5, 20),
                    AvatarUrl = "https://storage.test/avatar.png"
                },
                JobSeekerSkills = new List<JobSeekerSkill>(),
                JobSeekerPortfolioMedia = new List<JobSeekerPortfolioMedia>()
            },
            AiScreeningTask = new AiScreeningTask
            {
                Status = AiScreeningTaskStatus.Completed
            },
            ApplicationCriteriaResults = new List<ApplicationCriteriaResult>(),
            ApplicationStatusHistories = new List<ApplicationStatusHistory>(),
            Review = null
        };

        if (status != ApplicationStatus.Pending)
        {
            app.MoveToTestStatus(status);
        }

        return app;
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
        var query = new GetRecruiterCandidateDetailQuery(100, 1);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(query));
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
        var query = new GetRecruiterCandidateDetailQuery(100, 1);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(query));
        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
    }

    // =========================================================================
    // 2. KIỂM THỬ TỒN TẠI TÀI NGUYÊN & QUYỀN SỞ HỮU (404 NOT FOUND & 403 FORBIDDEN)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobNotFound()
    {
        // Arrange
        _jobRepo.JobToReturn = null;
        var handler = CreateHandler();
        var query = new GetRecruiterCandidateDetailQuery(999, 1);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(query));
        Assert.Equal(ErrorCode.JobNotFound, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobBelongsToAnotherRecruiter()
    {
        // Arrange
        _currentUser.UserId = "recruiter_owner_1";
        _jobRepo.JobToReturn = CreateSampleJob(recruiterId: "other_recruiter_2");
        var handler = CreateHandler();
        var query = new GetRecruiterCandidateDetailQuery(100, 1);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(query));
        Assert.Equal(ErrorCode.JobForbidden, ex.ErrorCode);
    }

    [Fact]
    public async Task CandidateOfferTimes_RestoreUtcKindWithoutChangingTheStoredClock()
    {
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = CreateSampleJob(recruiterId: "recruiter_test_1");
        var application = CreateSampleApplication(1, 100);
        var expires = new DateTime(2026, 12, 14, 23, 12, 40, DateTimeKind.Unspecified);
        application.OfferedAtUtc = expires.AddHours(-12);
        application.OfferExpiresAtUtc = expires;
        _appRepo.CandidateDetailToReturn = application;

        var detail = (await CreateHandler().HandleAsync(new GetRecruiterCandidateDetailQuery(100, 1))).Value;

        Assert.Equal(DateTimeKind.Utc, detail.OfferedAtUtc?.Kind);
        Assert.Equal(DateTimeKind.Utc, detail.OfferExpiresAtUtc?.Kind);
        Assert.Equal(expires.Ticks, detail.OfferExpiresAtUtc?.Ticks);
    }

    [Fact]
    public async Task HandleAsync_ShouldSucceed_WhenRecruiterIdMatchesCaseInsensitively()
    {
        // Arrange
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = CreateSampleJob(recruiterId: "RECRUITER_TEST_1");
        _appRepo.CandidateDetailToReturn = CreateSampleApplication(1, 100);

        var handler = CreateHandler();
        var query = new GetRecruiterCandidateDetailQuery(100, 1);

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.ApplicationId);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenApplicationNotFound()
    {
        // Arrange
        _jobRepo.JobToReturn = CreateSampleJob();
        _appRepo.CandidateDetailToReturn = null; // Đơn không tồn tại hoặc không thuộc Job này
        var handler = CreateHandler();
        var query = new GetRecruiterCandidateDetailQuery(100, 999);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(query));
        Assert.Equal(ErrorCode.ApplicationNotFound, ex.ErrorCode);
    }

    // =========================================================================
    // 3. KIỂM THỬ MAPPING CHI TIẾT ĐẦY ĐỦ, SĨ SỐ CA, UY TÍN & KẾT QUẢ AI
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldMapAllPropertiesAndMetricsCorrectly_WhenAllDataPresent()
    {
        // Arrange
        var job = CreateSampleJob();
        var app = CreateSampleApplication(1, 100, 10, "seeker_1");
        var nowUtc = DateTime.UtcNow;

        // Cài đặt danh sách ca làm việc và các đơn trong ca
        var slot = app.JobTimeSlot!;
        slot.Applications.Add(CreateAppWithStatus(101, ApplicationStatus.Confirmed));
        slot.Applications.Add(CreateAppWithStatus(102, ApplicationStatus.Completed));
        slot.Applications.Add(CreateAppWithStatus(103, ApplicationStatus.Offered, nowUtc.AddHours(2))); // Còn hạn
        slot.Applications.Add(CreateAppWithStatus(104, ApplicationStatus.Offered, nowUtc.AddHours(-1))); // Hết hạn
        slot.Applications.Add(CreateAppWithStatus(105, ApplicationStatus.Pending));
        slot.Applications.Add(CreateAppWithStatus(106, ApplicationStatus.Offered, null)); // Offer không set hạn -> vẫn tính là active

        // Cài đặt Kỹ năng của ứng viên
        app.JobSeeker!.JobSeekerSkills = new List<JobSeekerSkill>
        {
            new() { SkillId = 30, Skill = new Skill { Id = 30, Name = "Pha chế cà phê" }, ProficiencyLevel = ProficiencyLevel.Advanced },
            new() { SkillId = 10, Skill = new Skill { Id = 10, Name = "Tiếng Anh giao tiếp" }, ProficiencyLevel = ProficiencyLevel.Intermediate },
            new() { SkillId = 20, Skill = null!, ProficiencyLevel = ProficiencyLevel.Beginner } // Skill null -> bị bỏ qua
        };

        // Cài đặt Portfolio Media
        app.JobSeeker.JobSeekerPortfolioMedia = new List<JobSeekerPortfolioMedia>
        {
            new() { Id = 2, MediaType = PortfolioMediaType.Image, MediaUrl = "https://img.test/pic2.jpg", Caption = "Sản phẩm 2", DisplayOrder = 2 },
            new() { Id = 1, MediaType = PortfolioMediaType.Image, MediaUrl = "https://img.test/pic1.jpg", Caption = "Sản phẩm 1", DisplayOrder = 1 }
        };

        // Cài đặt Lịch sử trạng thái
        app.ApplicationStatusHistories = new List<ApplicationStatusHistory>
        {
            new() { Id = 1, OldStatus = null, NewStatus = "PENDING", ReasonCode = "INITIAL", Details = "Nộp đơn", ActorUserId = "seeker_1", CreatedAtUtc = DateTime.UtcNow.AddDays(-2) },
            new() { Id = 2, OldStatus = "PENDING", NewStatus = "OFFERED", ReasonCode = "QUALIFIED", Details = "Gửi offer", ActorUserId = "recruiter_test_1", CreatedAtUtc = DateTime.UtcNow.AddHours(-1) }
        };

        // Cài đặt Tiêu chí AI và Kết quả đánh giá
        app.ApplicationCriteriaResults = new List<ApplicationCriteriaResult>
        {
            new() { CriterionId = 1, MatchStatus = CriteriaMatchStatus.Match, AiReason = "TOEIC 750", EvaluatedAtUtc = DateTime.UtcNow.AddHours(-5) },
            new() { CriterionId = 2, MatchStatus = CriteriaMatchStatus.NoMatch, AiReason = "Chưa đủ 6 tháng", EvaluatedAtUtc = DateTime.UtcNow.AddHours(-5) }
        };

        // Cài đặt Review
        app.Review = new Review
        {
            Id = 555,
            Rating = 5,
            Comment = "Ứng viên rất đúng giờ và nhiệt tình",
            CreatedAtUtc = DateTime.UtcNow.AddHours(-2)
        };

        _jobRepo.JobToReturn = job;
        _appRepo.CandidateDetailToReturn = app;
        _appRepo.ReputationStatsToReturn = new Dictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>
        {
            ["seeker_1"] = (4.85, 15, 20, 0)
        };

        var handler = CreateHandler();
        var query = new GetRecruiterCandidateDetailQuery(100, 1);

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        var dto = result.Value;

        // Khóa định danh & ca làm
        Assert.Equal(1, dto.ApplicationId);
        Assert.Equal(100, dto.JobId);
        Assert.Equal("Nhân viên Barista", dto.JobTitle);
        Assert.Equal(10, dto.JobTimeSlotId);
        Assert.Equal(new DateOnly(2026, 11, 1), dto.WorkDate);
        Assert.Equal(new TimeSpan(8, 0, 0), dto.StartTime);
        Assert.Equal(new TimeSpan(12, 0, 0), dto.EndTime);

        // Sĩ số ca làm
        Assert.Equal(5, dto.ShiftVacancies);
        Assert.Equal(2, dto.ShiftConfirmedCount); // Confirmed (101) + Completed (102)
        Assert.Equal(2, dto.ShiftActiveOfferedCount); // Đơn 103 (còn hạn) + Đơn 106 (không set hạn)

        // Trạng thái đơn & Hồ sơ
        Assert.Equal(ApplicationStatus.Offered, dto.Status);
        Assert.Equal("Ứng viên có kỹ năng phù hợp", dto.StatusReason);
        Assert.Equal("Tôi có kinh nghiệm làm việc 1 năm", dto.CoverLetter);
        Assert.Equal("https://storage.test/cv1.pdf", dto.CvSnapshotUrl);
        Assert.Equal("Nguyễn Văn A", dto.FullName);
        Assert.Null(dto.Email);
        Assert.Null(dto.PhoneNumber);
        Assert.Equal(Gender.Male, dto.Gender);
        Assert.Equal(new DateOnly(2003, 5, 20), dto.DateOfBirth);
        Assert.Equal("https://storage.test/avatar.png", dto.AvatarUrl);
        Assert.Equal("123 Lê Văn Việt, TP Thủ Đức", dto.Address);
        Assert.Equal("Tôi là người chăm chỉ và có trách nhiệm", dto.SelfIntroduction);

        // Uy tín
        Assert.Equal(4.85, dto.AverageRating);
        Assert.Equal(15, dto.TotalReviewsCount);
        Assert.Equal(20, dto.CompletedShiftsCount);
        Assert.Equal(0, dto.NoShowCount);

        // Kỹ năng: Sắp xếp theo tên kỹ năng
        Assert.Equal(2, dto.Skills.Count);
        Assert.Equal("Pha chế cà phê", dto.Skills[0].SkillName);
        Assert.Equal("Tiếng Anh giao tiếp", dto.Skills[1].SkillName);

        // Portfolio Media: Sắp xếp theo DisplayOrder
        Assert.Equal(2, dto.PortfolioMedia.Count);
        Assert.Equal(1, dto.PortfolioMedia[0].Id);
        Assert.Equal(2, dto.PortfolioMedia[1].Id);

        // Lịch sử duyệt: Sắp xếp giảm dần theo thời gian
        Assert.Equal(2, dto.StatusHistory.Count);
        Assert.Equal("OFFERED", dto.StatusHistory[0].NewStatus);
        Assert.Equal("PENDING", dto.StatusHistory[1].NewStatus);

        // Đánh giá AI: COMPLETED và kết quả outer-join 2 tiêu chí
        Assert.Equal("COMPLETED", dto.AiScreeningStatus);
        Assert.Equal(66.67m, dto.AiMatchPercentage);
        Assert.Equal("REVIEW", dto.AiScreeningRecommendation);
        Assert.Equal(2, dto.CriteriaEvaluations.Count);
        Assert.Equal(CriteriaMatchStatus.Match, dto.CriteriaEvaluations[0].MatchStatus);
        Assert.Equal(100m, dto.CriteriaEvaluations[0].MatchPercentage);
        Assert.Equal(66.67m, dto.CriteriaEvaluations[0].WeightPercentage);
        Assert.Equal("TOEIC 750", dto.CriteriaEvaluations[0].AiReason);
        Assert.Equal(CriteriaMatchStatus.NoMatch, dto.CriteriaEvaluations[1].MatchStatus);
        Assert.Equal(33.33m, dto.CriteriaEvaluations[1].WeightPercentage);

        // Review
        Assert.NotNull(dto.Review);
        Assert.Equal(555, dto.Review.ReviewId);
        Assert.Equal(5, dto.Review.Rating);
        Assert.Equal("Ứng viên rất đúng giờ và nhiệt tình", dto.Review.Comment);
    }

    [Fact]
    public async Task HandleAsync_ShouldFallbackToUsername_WhenFullNameIsNullOrEmpty()
    {
        // Arrange
        var app = CreateSampleApplication(2, 100);
        app.JobSeeker!.User.FullName = null; // FullName null
        app.JobSeeker.User.Username = "fallback_username_test";

        _jobRepo.JobToReturn = CreateSampleJob();
        _appRepo.CandidateDetailToReturn = app;

        var handler = CreateHandler();
        var query = new GetRecruiterCandidateDetailQuery(100, 2);

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("fallback_username_test", result.Value.FullName);
    }

    [Fact]
    public async Task HandleAsync_ShouldSetAiScreeningStatusToNotRequired_WhenJobHasNoCriteria()
    {
        // Arrange
        var app = CreateSampleApplication(3, 100);
        app.Job!.JobCandidateCriteria.Clear(); // Không có tiêu chí nào

        _jobRepo.JobToReturn = CreateSampleJob();
        _appRepo.CandidateDetailToReturn = app;

        var handler = CreateHandler();
        var query = new GetRecruiterCandidateDetailQuery(100, 3);

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("NOT_REQUIRED", result.Value.AiScreeningStatus);
        Assert.Empty(result.Value.CriteriaEvaluations);
    }

    [Theory]
    [InlineData("Kinh nghiệm", 50, CriteriaMatchStatus.NoMatch, CriteriaMatchStatus.Match)]
    [InlineData("Tiếng Anh", 50, CriteriaMatchStatus.NoMatch, CriteriaMatchStatus.NoMatch)]
    [InlineData("Kinh nghiệm", 0, CriteriaMatchStatus.Unknown, CriteriaMatchStatus.Unknown)]
    [InlineData("Kinh nghiệm", null, CriteriaMatchStatus.NoMatch, CriteriaMatchStatus.NoMatch)]
    public async Task HandleAsync_UsesCurrentThresholdForRatedGeneralCriteria(
        string criterionName, int? score, CriteriaMatchStatus storedStatus, CriteriaMatchStatus effectiveStatus)
    {
        var app = CreateSampleApplication();
        app.Job!.JobCandidateCriteria =
        [
            new() { Id = 1, JobId = app.JobId, CriterionName = criterionName, IsRequired = true }
        ];
        app.AiScreeningTask = new AiScreeningTask { Status = AiScreeningTaskStatus.Completed };
        var stored = new ApplicationCriteriaResult
        {
            CriterionId = 1, MatchStatus = storedStatus, MatchPercentage = score
        };
        app.ApplicationCriteriaResults = [stored];
        _jobRepo.JobToReturn = app.Job;
        _appRepo.CandidateDetailToReturn = app;
        _scoringSettingsRepository.Settings = new(GeneralCriterionPassThreshold: 10);

        var result = await CreateHandler().HandleAsync(new GetRecruiterCandidateDetailQuery(app.JobId, app.Id));

        var criterion = Assert.Single(result.Value.CriteriaEvaluations);
        Assert.Equal(effectiveStatus, criterion.MatchStatus);
        Assert.Equal((decimal)(score ?? 0), criterion.MatchPercentage);
        Assert.Equal(storedStatus, stored.MatchStatus);
        Assert.Equal((decimal?)score, stored.MatchPercentage);
    }

    [Fact]
    public async Task HandleAsync_ShouldSetAiScreeningStatusToPending_WhenTaskIsNullAndJobHasCriteria()
    {
        // Arrange
        var app = CreateSampleApplication(4, 100);
        app.AiScreeningTask = null; // Task đang pending chưa tạo hoặc chưa xử lý
        app.AiConsentAtUtc = DateTime.UtcNow;

        _jobRepo.JobToReturn = CreateSampleJob();
        _appRepo.CandidateDetailToReturn = app;

        var handler = CreateHandler();
        var query = new GetRecruiterCandidateDetailQuery(100, 4);

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("PENDING", result.Value.AiScreeningStatus);
    }


    [Fact]
    public async Task HandleAsync_TellsTheRecruiterWhoJudgesEachCriterionAndWhyItNeedsReview()
    {
        // Arrange
        var app = CreateSampleApplication(4, 100);
        app.AiScreeningTask = null; // Task đang pending chưa tạo hoặc chưa xử lý
        app.AiConsentAtUtc = DateTime.UtcNow;

        _jobRepo.JobToReturn = CreateSampleJob();
        _appRepo.CandidateDetailToReturn = app;

        var handler = CreateHandler();
        var query = new GetRecruiterCandidateDetailQuery(100, 4);

        // Act
        app.Job!.JobCandidateCriteria.Add(new JobCandidateCriterion { Id = 3, CriterionName = "Giới tính", CriterionValue = "Nữ", IsRequired = true });
        app.Job.JobCandidateCriteria.Add(new JobCandidateCriterion { Id = 4, CriterionName = "Độ tuổi", CriterionValue = "18 - 25" });
        app.AiScreeningTask = new AiScreeningTask
        {
            Id = 1, ApplicationId = app.Id, Status = AiScreeningTaskStatus.ManualReview, LastError = "CV_UNREADABLE"
        };

        var result = await handler.HandleAsync(query);

        // Assert
        Assert.Equal("MANUAL_REVIEW", result.Value.AiScreeningStatus);
        Assert.Equal("CV_UNREADABLE", result.Value.AiManualReviewReason);
        var evaluations = result.Value.CriteriaEvaluations;
        Assert.Equal(["AI", "AI", "RECRUITER", "SYSTEM"], evaluations.Select(item => item.EvaluatedBy));
        Assert.True(result.Value.HasAiConsent);

        app.AiConsentAtUtc = null;
        Assert.False((await handler.HandleAsync(query)).Value.HasAiConsent);
        Assert.Equal([50m, 25m, 0m, 25m], evaluations.Select(item => item.WeightPercentage!.Value));
    }

    [Fact]
    public async Task HandleAsync_ShouldSetEvaluationToNull_WhenCriterionNotEvaluatedYet()
    {
        // Arrange: Job có tiêu chí Id 1 và 2, nhưng ApplicationCriteriaResults chưa có bản ghi nào
        var app = CreateSampleApplication(5, 100);
        app.ApplicationCriteriaResults.Clear();

        _jobRepo.JobToReturn = CreateSampleJob();
        _appRepo.CandidateDetailToReturn = app;

        var handler = CreateHandler();
        var query = new GetRecruiterCandidateDetailQuery(100, 5);

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.CriteriaEvaluations.Count);
        Assert.Null(result.Value.CriteriaEvaluations[0].MatchStatus);
        Assert.Null(result.Value.CriteriaEvaluations[0].AiReason);
        Assert.Null(result.Value.CriteriaEvaluations[1].MatchStatus);
    }

    [Fact]
    public async Task HandleAsync_ShouldHandleNullNavigationPropertiesGracefully()
    {
        // Arrange: Đơn tối giản, các quan hệ lồng nhau bị null
        var minimalApp = new ApplicationEntity
        {
            Id = 6,
            JobId = 100,
            JobTimeSlotId = 10,
            JobSeekerId = "seeker_min",
            Job = null!,
            JobTimeSlot = null!,
            JobSeeker = null!,
            Review = null
        };

        _jobRepo.JobToReturn = CreateSampleJob();
        _appRepo.CandidateDetailToReturn = minimalApp;

        var handler = CreateHandler();
        var query = new GetRecruiterCandidateDetailQuery(100, 6);

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("Nhân viên Barista", result.Value.JobTitle); // Fallback to job.Title khi app.Job == null
        Assert.Equal(string.Empty, result.Value.FullName);
        Assert.Equal(0, result.Value.ShiftVacancies);
        Assert.Equal(0, result.Value.ShiftConfirmedCount);
        Assert.Equal(0, result.Value.ShiftActiveOfferedCount);
        Assert.Equal("NOT_REQUIRED", result.Value.AiScreeningStatus); // Fallback khi jobCriteria rỗng
        Assert.Null(result.Value.Review);
        Assert.Empty(result.Value.Skills);
        Assert.Empty(result.Value.PortfolioMedia);
    }

    // =========================================================================
    // 4. KIỂM THỬ CHUYỂN TIẾP THAM SỐ VÀ CANCELLATION TOKEN
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldForwardCancellationTokenAndParametersToRepositories()
    {
        // Arrange
        _jobRepo.JobToReturn = CreateSampleJob();
        _appRepo.CandidateDetailToReturn = CreateSampleApplication(10, 100);

        var handler = CreateHandler();
        var query = new GetRecruiterCandidateDetailQuery(100, 10);
        using var cts = new CancellationTokenSource();

        // Act
        var result = await handler.HandleAsync(query, cts.Token);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(100, _jobRepo.CapturedJobId);
        Assert.Equal(cts.Token, _jobRepo.CapturedCancellationToken);
        Assert.Equal(100, _appRepo.CapturedJobId);
        Assert.Equal(10, _appRepo.CapturedApplicationId);
        Assert.Equal(cts.Token, _appRepo.CapturedCancellationToken);
    }

    // =========================================================================
    // 5. NULL FALLBACK & RESILIENCE TESTS (BRANCH COVERAGE 100%)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_Succeeds_WhenJobTimeSlotIsNull_AndUsesFallbackValues()
    {
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = CreateSampleJob();
        var app = CreateSampleApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending);
        app.JobTimeSlot = null!;
        _appRepo.CandidateDetailToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new GetRecruiterCandidateDetailQuery(100, 1));

        Assert.True(result.IsSuccess);
        var dto = result.Value;
        Assert.Equal(DateOnly.MinValue, dto.WorkDate);
        Assert.Equal(TimeSpan.Zero, dto.StartTime);
        Assert.Equal(TimeSpan.Zero, dto.EndTime);
        Assert.Equal(0, dto.ShiftVacancies);
        Assert.Equal(0, dto.ShiftConfirmedCount);
        Assert.Equal(0, dto.ShiftActiveOfferedCount);
    }

    [Fact]
    public async Task HandleAsync_Succeeds_WhenFullNameIsNull_AndFallsBackToUsername()
    {
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = CreateSampleJob();
        var app = CreateSampleApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending);
        app.JobSeeker.User.FullName = null;
        app.JobSeeker.User.Username = "user_fallback_name";
        _appRepo.CandidateDetailToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new GetRecruiterCandidateDetailQuery(100, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal("user_fallback_name", result.Value.FullName);
    }

    [Fact]
    public async Task HandleAsync_Succeeds_WhenJobSeekerOrUserIsNull_AndUsesEmptyAndNullFallbacks()
    {
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = CreateSampleJob();
        var app = CreateSampleApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending);
        app.JobSeeker = null!;
        _appRepo.CandidateDetailToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new GetRecruiterCandidateDetailQuery(100, 1));

        Assert.True(result.IsSuccess);
        var dto = result.Value;
        Assert.Equal(string.Empty, dto.FullName);
        Assert.Null(dto.Email);
        Assert.Null(dto.PhoneNumber);
        Assert.Empty(dto.Skills);
        Assert.Empty(dto.PortfolioMedia);
    }

    [Fact]
    public async Task HandleAsync_Succeeds_WhenAppJobIsNull_AndFallsBackToJobRepositoryTitle()
    {
        _currentUser.UserId = "recruiter_test_1";
        var job = CreateSampleJob(recruiterId: "recruiter_test_1", jobId: 100);
        job.Title = "Tiêu đề từ JobRepo";
        _jobRepo.JobToReturn = job;

        var app = CreateSampleApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending);
        app.Job = null!;
        _appRepo.CandidateDetailToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new GetRecruiterCandidateDetailQuery(100, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal("Tiêu đề từ JobRepo", result.Value.JobTitle);
    }

    [Fact]
    public async Task HandleAsync_Succeeds_WhenAppJobTitleIsNull_AndFallsBackToJobRepositoryTitle()
    {
        _currentUser.UserId = "recruiter_test_1";
        var job = CreateSampleJob(recruiterId: "recruiter_test_1", jobId: 100);
        job.Title = "Tiêu đề từ JobRepo";
        _jobRepo.JobToReturn = job;

        var app = CreateSampleApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending);
        app.Job.Title = null!;
        _appRepo.CandidateDetailToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new GetRecruiterCandidateDetailQuery(100, 1));

        Assert.True(result.IsSuccess);
        Assert.Equal("Tiêu đề từ JobRepo", result.Value.JobTitle);
    }

    [Fact]
    public async Task HandleAsync_Succeeds_WhenJobSeekerHasNullUser_AndUsesFallbacks()
    {
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = CreateSampleJob();
        var app = CreateSampleApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending);
        app.JobSeeker.User = null!;
        _appRepo.CandidateDetailToReturn = app;

        var handler = CreateHandler();
        var result = await handler.HandleAsync(new GetRecruiterCandidateDetailQuery(100, 1));

        Assert.True(result.IsSuccess);
        var dto = result.Value;
        Assert.Equal(string.Empty, dto.FullName);
        Assert.Null(dto.Email);
        Assert.Null(dto.PhoneNumber);
        Assert.Null(dto.Gender);
        Assert.Null(dto.DateOfBirth);
        Assert.Null(dto.AvatarUrl);
    }

    [Fact]
    public async Task HandleAsync_ShouldMapReviewIsHiddenTrue_WhenReviewIsHiddenByAdmin()
    {
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = CreateSampleJob();
        var app = CreateSampleApplication(1, 100, 10, "seeker_1", ApplicationStatus.Completed);
        app.Review = new Review
        {
            Id = 777,
            Rating = 2,
            Comment = "Bình luận vi phạm đã bị ẩn",
            IsHidden = true,
            CreatedAtUtc = DateTime.UtcNow.AddDays(-1)
        };
        _appRepo.CandidateDetailToReturn = app;

        var result = await CreateHandler().HandleAsync(new GetRecruiterCandidateDetailQuery(100, 1));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value.Review);
        Assert.True(result.Value.Review.IsHidden);
        Assert.Equal(777, result.Value.Review.ReviewId);
    }

    [Fact]
    public async Task HandleAsync_ShouldDeduplicateCriteriaResultsByLatestEvaluatedAtUtc_WhenDuplicateCriterionIdsExist()
    {
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = CreateSampleJob();
        var app = CreateSampleApplication(1, 100, 10, "seeker_1", ApplicationStatus.Pending);
        var olderTime = new DateTime(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc);
        var newerTime = new DateTime(2026, 11, 1, 10, 0, 0, DateTimeKind.Utc);
        app.ApplicationCriteriaResults = new List<ApplicationCriteriaResult>
        {
            new() { Id = 1, CriterionId = 1, MatchStatus = CriteriaMatchStatus.NoMatch, AiReason = "Kết quả cũ", EvaluatedAtUtc = olderTime },
            new() { Id = 2, CriterionId = 1, MatchStatus = CriteriaMatchStatus.Match, AiReason = "Kết quả mới nhất", EvaluatedAtUtc = newerTime }
        };
        _appRepo.CandidateDetailToReturn = app;

        var result = await CreateHandler().HandleAsync(new GetRecruiterCandidateDetailQuery(100, 1));

        Assert.True(result.IsSuccess);
        var eval1 = result.Value.CriteriaEvaluations.Single(e => e.CriterionId == 1);
        Assert.Equal(CriteriaMatchStatus.Match, eval1.MatchStatus);
        Assert.Equal("Kết quả mới nhất", eval1.AiReason);
        Assert.Equal(newerTime, eval1.EvaluatedAtUtc);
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
        public ApplicationEntity? CandidateDetailToReturn { get; set; }
        public IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)> ReputationStatsToReturn { get; set; }
            = new Dictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>();

        public long CapturedJobId { get; private set; }
        public long CapturedApplicationId { get; private set; }
        public CancellationToken CapturedCancellationToken { get; private set; }

        public Task<ApplicationEntity?> GetCandidateApplicationDetailAsync(long jobId, long applicationId, CancellationToken cancellationToken = default)
        {
            CapturedJobId = jobId;
            CapturedApplicationId = applicationId;
            CapturedCancellationToken = cancellationToken;
            return Task.FromResult(CandidateDetailToReturn);
        }

        public Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(
            IReadOnlyCollection<string> jobSeekerIds,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(ReputationStatsToReturn);
        }

        public Task<ApplicationEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult<ApplicationEntity?>(null);
        public Task<IReadOnlyList<ApplicationEntity>> GetBySeekerIdAsync(string seekerId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ApplicationEntity>>(new List<ApplicationEntity>());
        public Task<IReadOnlyList<ApplicationEntity>> GetByTimeSlotIdAsync(long timeSlotId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ApplicationEntity>>(new List<ApplicationEntity>());
        public Task AddAsync(ApplicationEntity application, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(ApplicationEntity application, CancellationToken cancellationToken = default) => Task.CompletedTask;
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
    }
}
