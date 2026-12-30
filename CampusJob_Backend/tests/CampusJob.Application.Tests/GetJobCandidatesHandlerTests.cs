using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Queries.GetJobCandidates;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class GetJobCandidatesHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobRepository _jobRepo = new();
    private readonly FakeApplicationRepository _appRepo = new();
    private readonly CandidateScoringSettingsRepositoryStub _scoringSettingsRepository = new();

    [Theory]
    [InlineData(JobType.RecurringParttime)]
    [InlineData(JobType.ProjectDeadline)]
    public async Task HandleAsync_MapsCandidatesWithoutASpecificTimeSlot(JobType jobType)
    {
        var job = CreateSampleJob();
        job.JobType = jobType;
        job.Vacancies = 5;
        job.JobTimeSlots.Clear();
        job.Deadline = jobType == JobType.ProjectDeadline
            ? new DateTime(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc)
            : null;
        _jobRepo.JobToReturn = job;
        var application = CreateApplication(1, job.Id, 0, "seeker_1", ApplicationStatus.Confirmed);
        application.OfferedAtUtc = new DateTime(2026, 11, 28, 11, 12, 40, DateTimeKind.Unspecified);
        application.OfferExpiresAtUtc = application.OfferedAtUtc.Value.AddHours(12);
        application.Job = job;
        application.JobTimeSlotId = null;
        job.Applications.Add(application);
        long? groupId = null;
        if (jobType == JobType.RecurringParttime)
        {
            var group = new JobRecurringShift
            {
                Id = 21, ShiftName = "Ca sáng", DaysOfWeek = "[1,3]", StartDate = new DateOnly(2026, 12, 1),
                StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12),
                Vacancies = 3, Applications = [application]
            };
            application.JobRecurringShift = group;
            application.JobRecurringShiftId = groupId = group.Id;
            job.RecurringShifts.Add(group);
        }
        _appRepo.CandidatesToReturn = ([application], 1);

        var result = await CreateHandler().HandleAsync(new GetJobCandidatesQuery { JobId = job.Id, JobRecurringShiftId = groupId });

        Assert.True(result.IsSuccess);
        Assert.Equal(groupId, _appRepo.CapturedJobRecurringShiftId);
        var candidate = Assert.Single(result.Value.Items);
        Assert.Equal(DateTimeKind.Utc, candidate.OfferedAtUtc?.Kind);
        Assert.Equal(DateTimeKind.Utc, candidate.OfferExpiresAtUtc?.Kind);
        Assert.Equal(jobType, candidate.JobType);
        Assert.Null(candidate.JobTimeSlotId);
        Assert.Equal(groupId, candidate.JobRecurringShiftId);
        Assert.Equal(groupId.HasValue ? "Ca sáng" : null, candidate.RecurringShiftName);
        Assert.Equal(groupId.HasValue ? new DateOnly(2026, 12, 1) : new DateOnly(2026, 12, 3), candidate.WorkDate);
        Assert.Equal(groupId.HasValue ? 3 : 5, candidate.ShiftVacancies);
        Assert.Equal(1, candidate.ShiftConfirmedCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowJobShiftNotFound_WhenRecurringShiftIdDoesNotBelongToJob()
    {
        var job = CreateSampleJob();
        job.JobType = JobType.RecurringParttime;
        job.RecurringShifts = new List<JobRecurringShift>
        {
            new() { Id = 11, JobId = job.Id, ShiftName = "Ca sáng", DaysOfWeek = "[1,2,3]", StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12), StartDate = new DateOnly(2026, 12, 1), EndDate = new DateOnly(2026, 12, 31), Vacancies = 3 }
        };
        _jobRepo.JobToReturn = job;

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            CreateHandler().HandleAsync(new GetJobCandidatesQuery { JobId = job.Id, JobRecurringShiftId = 999 }));

        Assert.Equal(ErrorCode.JobShiftNotFound, ex.ErrorCode);
    }

    private GetJobCandidatesHandler CreateHandler()
    {
        return new GetJobCandidatesHandler(_currentUser, _jobRepo, _appRepo, _scoringSettingsRepository);
    }

    private static Job CreateSampleJob(string recruiterId = "recruiter_test_1", long jobId = 100)
    {
        return new Job
        {
            Id = jobId,
            RecruiterId = recruiterId,
            Title = "Nhân viên phục vụ quán cafe",
            JobTimeSlots = new List<JobTimeSlot>
            {
                new()
                {
                    Id = 1,
                    JobId = jobId,
                    WorkDate = new DateOnly(2026, 11, 1),
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(12, 0, 0),
                    Vacancies = 5,
                    Applications = new List<ApplicationEntity>()
                },
                new()
                {
                    Id = 2,
                    JobId = jobId,
                    WorkDate = new DateOnly(2026, 11, 2),
                    StartTime = new TimeSpan(13, 0, 0),
                    EndTime = new TimeSpan(17, 0, 0),
                    Vacancies = 3,
                    Applications = new List<ApplicationEntity>()
                }
            },
            JobCandidateCriteria = new List<JobCandidateCriterion>
            {
                new() { Id = 1, JobId = jobId, CriterionName = "Tiếng Anh", CriterionValue = "Giao tiếp cơ bản", IsRequired = true },
                new() { Id = 2, JobId = jobId, CriterionName = "Kinh nghiệm", CriterionValue = ">= 3 tháng", IsRequired = false }
            }
        };
    }

    private static ApplicationEntity CreateApplication(
        long id,
        long jobId,
        long jobTimeSlotId,
        string jobSeekerId,
        ApplicationStatus status,
        DateTime? offerExpiresAtUtc = null)
    {
        var app = new ApplicationEntity
        {
            Id = id,
            JobId = jobId,
            JobTimeSlotId = jobTimeSlotId,
            JobSeekerId = jobSeekerId,
            OfferExpiresAtUtc = offerExpiresAtUtc,
            AppliedAtUtc = DateTime.UtcNow.AddDays(-1),
            JobSeeker = new JobSeeker
            {
                Id = jobSeekerId,
                User = new User
                {
                    Id = jobSeekerId,
                    FullName = "Nguyễn Văn " + id,
                    Username = "user_" + id,
                    Email = $"candidate{id}@test.com",
                    PhoneNumber = "090123456" + id,
                    AvatarUrl = $"https://img.test/avatar_{id}.png"
                },
                JobSeekerSkills = new List<JobSeekerSkill>()
            }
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
        var query = new GetJobCandidatesQuery { JobId = 100 };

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
        var query = new GetJobCandidatesQuery { JobId = 100 };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(query));
        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
    }

    // =========================================================================
    // 2. KIỂM THỬ CHUẨN HÓA THAM SỐ PHÂN TRANG (PAGINATION NORMALIZATION)
    // =========================================================================

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public async Task HandleAsync_ShouldNormalizePageNumberToOne_WhenPageNumberIsZeroOrNegative(int invalidPageNumber)
    {
        // Arrange
        _jobRepo.JobToReturn = CreateSampleJob();
        _appRepo.CandidatesToReturn = (Array.Empty<ApplicationEntity>(), 0);
        var handler = CreateHandler();
        var query = new GetJobCandidatesQuery { JobId = 100, PageNumber = invalidPageNumber, PageSize = 10 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(1, _appRepo.CapturedPageNumber);
        Assert.Equal(1, result.Value.PageNumber);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-50)]
    public async Task HandleAsync_ShouldNormalizePageSizeToTen_WhenPageSizeIsZeroOrNegative(int invalidPageSize)
    {
        // Arrange
        _jobRepo.JobToReturn = CreateSampleJob();
        _appRepo.CandidatesToReturn = (Array.Empty<ApplicationEntity>(), 0);
        var handler = CreateHandler();
        var query = new GetJobCandidatesQuery { JobId = 100, PageNumber = 1, PageSize = invalidPageSize };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(10, _appRepo.CapturedPageSize);
        Assert.Equal(10, result.Value.PageSize);
    }

    [Theory]
    [InlineData(51)]
    [InlineData(100)]
    public async Task HandleAsync_ShouldCapPageSizeToFifty_WhenPageSizeExceedsFifty(int largePageSize)
    {
        // Arrange
        _jobRepo.JobToReturn = CreateSampleJob();
        _appRepo.CandidatesToReturn = (Array.Empty<ApplicationEntity>(), 0);
        var handler = CreateHandler();
        var query = new GetJobCandidatesQuery { JobId = 100, PageNumber = 1, PageSize = largePageSize };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(50, _appRepo.CapturedPageSize);
        Assert.Equal(50, result.Value.PageSize);
    }

    [Fact]
    public async Task HandleAsync_ShouldKeepValidPageNumberAndPageSize_WhenWithinRange()
    {
        // Arrange
        _jobRepo.JobToReturn = CreateSampleJob();
        _appRepo.CandidatesToReturn = (Array.Empty<ApplicationEntity>(), 0);
        var handler = CreateHandler();
        var query = new GetJobCandidatesQuery { JobId = 100, PageNumber = 3, PageSize = 25 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(3, _appRepo.CapturedPageNumber);
        Assert.Equal(25, _appRepo.CapturedPageSize);
        Assert.Equal(3, result.Value.PageNumber);
        Assert.Equal(25, result.Value.PageSize);
    }

    // =========================================================================
    // 3. KIỂM THỬ TỒN TẠI TÀI NGUYÊN & QUYỀN SỞ HỮU (404 NOT FOUND & 403 FORBIDDEN)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobNotFound()
    {
        // Arrange
        _jobRepo.JobToReturn = null;
        var handler = CreateHandler();
        var query = new GetJobCandidatesQuery { JobId = 999 };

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
        var query = new GetJobCandidatesQuery { JobId = 100 };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(query));
        Assert.Equal(ErrorCode.JobForbidden, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldSucceed_WhenRecruiterIdMatchesCaseInsensitively()
    {
        // Arrange
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = CreateSampleJob(recruiterId: "RECRUITER_TEST_1");
        _appRepo.CandidatesToReturn = (Array.Empty<ApplicationEntity>(), 0);
        var handler = CreateHandler();
        var query = new GetJobCandidatesQuery { JobId = 100 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
    }

    // =========================================================================
    // 4. KIỂM THỬ XÁC THỰC CA LÀM VIỆC (JOB SHIFT VERIFICATION)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobTimeSlotIdDoesNotBelongToJob()
    {
        // Arrange: Job chỉ có ca 1 và 2, nhưng query lọc ca 999
        _jobRepo.JobToReturn = CreateSampleJob();
        var handler = CreateHandler();
        var query = new GetJobCandidatesQuery { JobId = 100, JobTimeSlotId = 999 };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(query));
        Assert.Equal(ErrorCode.JobShiftNotFound, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldSucceed_WhenJobTimeSlotIdBelongsToJob()
    {
        // Arrange
        _jobRepo.JobToReturn = CreateSampleJob();
        _appRepo.CandidatesToReturn = (Array.Empty<ApplicationEntity>(), 0);
        var handler = CreateHandler();
        var query = new GetJobCandidatesQuery { JobId = 100, JobTimeSlotId = 1 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(1, _appRepo.CapturedJobTimeSlotId);
    }

    [Fact]
    public async Task HandleAsync_ShouldSucceed_WhenJobTimeSlotIdIsNull()
    {
        // Arrange
        _jobRepo.JobToReturn = CreateSampleJob();
        _appRepo.CandidatesToReturn = (Array.Empty<ApplicationEntity>(), 0);
        var handler = CreateHandler();
        var query = new GetJobCandidatesQuery { JobId = 100, JobTimeSlotId = null };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Null(_appRepo.CapturedJobTimeSlotId);
    }

    // =========================================================================
    // 5. KIỂM THỬ KHI CHƯA CÓ ỨNG VIÊN NÀO NỘP ĐƠN (EMPTY RESULTS)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldReturnEmptyPaginatedResult_WhenJobHasNoApplications()
    {
        // Arrange
        _jobRepo.JobToReturn = CreateSampleJob();
        _appRepo.CandidatesToReturn = (Array.Empty<ApplicationEntity>(), 0);
        var handler = CreateHandler();
        var query = new GetJobCandidatesQuery { JobId = 100, PageNumber = 1, PageSize = 10 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
        Assert.Equal(0, result.Value.TotalCount);
        Assert.Equal(1, result.Value.PageNumber);
        Assert.Equal(10, result.Value.PageSize);
    }

    // =========================================================================
    // 6. KIỂM THỬ MAPPING CHI TIẾT ỨNG VIÊN, SĨ SỐ CA, UY TÍN & KẾT QUẢ AI
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldCorrectlyMapCandidatesAndCalculateMetrics()
    {
        // Arrange
        var job = CreateSampleJob();
        var nowUtc = DateTime.UtcNow;

        // Ca 1 có các đơn: 1 Confirmed, 1 Completed, 1 Offered còn hạn, 1 Offered hết hạn, 1 Pending
        var shift1 = job.JobTimeSlots.First(s => s.Id == 1);
        shift1.Applications.Add(CreateApplication(1, job.Id, 1, "seeker_1", ApplicationStatus.Confirmed));
        shift1.Applications.Add(CreateApplication(2, job.Id, 1, "seeker_2", ApplicationStatus.Completed));
        shift1.Applications.Add(CreateApplication(3, job.Id, 1, "seeker_3", ApplicationStatus.Offered, nowUtc.AddHours(2)));
        shift1.Applications.Add(CreateApplication(4, job.Id, 1, "seeker_4", ApplicationStatus.Offered, nowUtc.AddHours(-1))); // Expired
        shift1.Applications.Add(CreateApplication(5, job.Id, 1, "seeker_5", ApplicationStatus.Pending));

        // Ứng viên chính cần kiểm tra mapping (seeker_1)
        var targetApp = shift1.Applications.First(a => a.Id == 1);
        targetApp.CvSnapshotUrl = "https://storage.test/cv1.pdf";
        targetApp.JobTimeSlot = shift1;
        targetApp.JobSeeker.JobSeekerSkills = new List<JobSeekerSkill>
        {
            new() { JobSeekerId = "seeker_1", SkillId = 10, Skill = new Skill { Id = 10, Name = "Pha chế" } },
            new() { JobSeekerId = "seeker_1", SkillId = 20, Skill = new Skill { Id = 20, Name = "Tiếng Anh" } }
        };
        targetApp.AiScreeningTask = new AiScreeningTask
        {
            Status = AiScreeningTaskStatus.Completed
        };
        targetApp.ApplicationCriteriaResults = new List<ApplicationCriteriaResult>
        {
            new() { CriterionId = 1, MatchStatus = CriteriaMatchStatus.Match },
            new() { CriterionId = 2, MatchStatus = CriteriaMatchStatus.NoMatch }
        };
        targetApp.Review = new Review
        {
            Id = 888,
            Rating = 5,
            Comment = "Làm việc rất chăm chỉ"
        };

        _jobRepo.JobToReturn = job;
        _appRepo.CandidatesToReturn = (new List<ApplicationEntity> { targetApp }, 1);
        _appRepo.ReputationStatsToReturn = new Dictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>
        {
            ["seeker_1"] = (4.75, 8, 12, 1)
        };

        var handler = CreateHandler();
        var query = new GetJobCandidatesQuery { JobId = 100 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        var candidate = result.Value.Items.First();

        // Khóa định danh & ca làm
        Assert.Equal(1, candidate.ApplicationId);
        Assert.Equal(100, candidate.JobId);
        Assert.Equal(1, candidate.JobTimeSlotId);
        Assert.Equal(new DateOnly(2026, 11, 1), candidate.WorkDate);
        Assert.Equal(new TimeSpan(8, 0, 0), candidate.StartTime);
        Assert.Equal(new TimeSpan(12, 0, 0), candidate.EndTime);

        // Sĩ số ca: ConfirmedCount = 1 (Confirmed) + 1 (Completed) = 2
        Assert.Equal(5, candidate.ShiftVacancies);
        Assert.Equal(2, candidate.ShiftConfirmedCount);
        Assert.Equal(1, candidate.ShiftActiveOfferedCount); // Chỉ đơn 3 còn hạn

        // Thông tin ứng viên
        Assert.Equal("seeker_1", candidate.JobSeekerId);
        Assert.Equal("Nguyễn Văn 1", candidate.FullName);
        Assert.Equal("candidate1@test.com", candidate.Email);
        Assert.Equal("0901234561", candidate.PhoneNumber);
        Assert.Equal("https://img.test/avatar_1.png", candidate.AvatarUrl);
        Assert.Equal(new List<string> { "Pha chế", "Tiếng Anh" }, candidate.Skills);

        // Uy tín & đánh giá
        Assert.Equal(4.75, candidate.AverageRating);
        Assert.Equal(8, candidate.TotalReviewsCount);
        Assert.Equal(12, candidate.CompletedShiftsCount);
        Assert.Equal(1, candidate.NoShowCount);

        // Vòng đời đơn
        Assert.Equal(ApplicationStatus.Confirmed, candidate.Status);
        Assert.True(candidate.HasCvSnapshot);
        Assert.True(candidate.HasReview);

        // The matched required criterion contributes twice the weight of the preferred criterion.
        Assert.Equal("COMPLETED", candidate.AiScreeningStatus);
        Assert.Equal(66.67m, candidate.AiMatchPercentage);
        Assert.Equal(1, candidate.MatchedCriteriaCount);
        Assert.Equal(2, candidate.TotalCriteriaCount);
    }

    [Fact]
    public async Task HandleAsync_MapsDifferentPercentagesForCandidatesWhoBothMatch()
    {
        var job = CreateSampleJob();
        job.JobCandidateCriteria.Remove(job.JobCandidateCriteria.Last());
        _jobRepo.JobToReturn = job;
        var criterionId = job.JobCandidateCriteria.Single().Id;
        var applicants = new[]
        {
            CreateApplication(1, job.Id, 1, "seeker_1", ApplicationStatus.Pending),
            CreateApplication(2, job.Id, 1, "seeker_2", ApplicationStatus.Pending)
        };
        var percentages = new[] { 100m, 94.44m };
        for (var i = 0; i < applicants.Length; i++)
        {
            applicants[i].AiScreeningTask = new AiScreeningTask { Status = AiScreeningTaskStatus.Completed };
            applicants[i].ApplicationCriteriaResults.Add(new ApplicationCriteriaResult
            {
                CriterionId = criterionId,
                MatchStatus = CriteriaMatchStatus.Match,
                MatchPercentage = percentages[i]
            });
        }
        _appRepo.CandidatesToReturn = (applicants, applicants.Length);

        var result = await CreateHandler().HandleAsync(new GetJobCandidatesQuery { JobId = job.Id });

        Assert.Equal(new decimal?[] { 100m, 94.44m }, result.Value.Items.Select(candidate => candidate.AiMatchPercentage));
    }

    [Fact]
    public async Task HandleAsync_PublishesAnUnconditionalMismatchForOneFailedRequiredCriterion()
    {
        var job = CreateSampleJob();
        job.JobCandidateCriteria.Add(new JobCandidateCriterion
        {
            Id = 3, JobId = job.Id, CriterionName = "Lịch làm cố định", IsRequired = true
        });
        _jobRepo.JobToReturn = job;
        var app = CreateApplication(1, job.Id, 1, "seeker_1", ApplicationStatus.Pending);
        app.AiScreeningTask = new AiScreeningTask { Status = AiScreeningTaskStatus.Completed };
        app.ApplicationCriteriaResults =
        [
            new() { CriterionId = 1, MatchStatus = CriteriaMatchStatus.NoMatch, MatchPercentage = 79m },
            new() { CriterionId = 2, MatchStatus = CriteriaMatchStatus.Match, MatchPercentage = 100m },
            new() { CriterionId = 3, MatchStatus = CriteriaMatchStatus.Match, MatchPercentage = 100m }
        ];
        _appRepo.CandidatesToReturn = (new[] { app }, 1);

        var result = await CreateHandler().HandleAsync(new GetJobCandidatesQuery { JobId = job.Id });

        var candidate = Assert.Single(result.Value.Items);
        Assert.Equal(0m, candidate.AiMatchPercentage);
        Assert.Equal("REQUIRED_CRITERIA_NOT_MET", candidate.AiScreeningRecommendation);
        Assert.Equal(ApplicationStatus.Pending, candidate.Status);
        Assert.Equal(2, candidate.MatchedCriteriaCount);
    }

    [Theory]
    [InlineData(1, 3, 95, false, 95, "PRIORITY_REVIEW")]
    [InlineData(1, 3, 96, false, 95, "REVIEW")]
    [InlineData(3, 1, 90, false, 85, "REVIEW")]
    [InlineData(3, 1, 70, true, 0, "REQUIRED_CRITERIA_NOT_MET")]
    public async Task HandleAsync_AppliesSavedScoringSettingsToExistingResults(
        int requiredWeight, int preferredWeight, int priorityThreshold, bool enforceRequiredCriteria,
        int expectedScore, string expectedRecommendation)
    {
        var job = CreateSampleJob();
        _jobRepo.JobToReturn = job;
        var app = CreateApplication(1, job.Id, 1, "seeker_1", ApplicationStatus.Pending);
        app.AiScreeningTask = new AiScreeningTask { Status = AiScreeningTaskStatus.Completed };
        app.ApplicationCriteriaResults =
        [
            new() { CriterionId = 1, MatchStatus = CriteriaMatchStatus.NoMatch, MatchPercentage = 80m },
            new() { CriterionId = 2, MatchStatus = CriteriaMatchStatus.Match, MatchPercentage = 100m }
        ];
        _appRepo.CandidatesToReturn = (new[] { app }, 1);
        _scoringSettingsRepository.Settings = new(requiredWeight, preferredWeight, priorityThreshold, enforceRequiredCriteria);

        var result = await CreateHandler().HandleAsync(new GetJobCandidatesQuery { JobId = job.Id });

        var candidate = Assert.Single(result.Value.Items);
        Assert.Equal((decimal?)expectedScore, candidate.AiMatchPercentage);
        Assert.Equal(expectedRecommendation, candidate.AiScreeningRecommendation);
    }

    [Theory]
    [InlineData(10, "MATCH", 50, "REVIEW")]
    [InlineData(50, "MATCH", 50, "REVIEW")]
    [InlineData(51, "NO_MATCH", 0, "REQUIRED_CRITERIA_NOT_MET")]
    public async Task HandleAsync_ReclassifiesStoredGeneralScoreWithCurrentThreshold(
        int threshold, string expectedStatus, int expectedOverall, string expectedRecommendation)
    {
        var job = CreateSampleJob();
        job.JobCandidateCriteria =
        [
            new() { Id = 1, JobId = job.Id, CriterionName = "Đáp ứng tối thiểu 4 ca/tuần", IsRequired = true }
        ];
        _jobRepo.JobToReturn = job;
        _scoringSettingsRepository.Settings = new(GeneralCriterionPassThreshold: threshold);
        var app = CreateApplication(1, job.Id, 1, "seeker_1", ApplicationStatus.Pending);
        app.AiScreeningTask = new AiScreeningTask { Status = AiScreeningTaskStatus.Completed };
        var stored = new ApplicationCriteriaResult
        {
            CriterionId = 1, MatchStatus = CriteriaMatchStatus.NoMatch, MatchPercentage = 50m
        };
        app.ApplicationCriteriaResults = [stored];
        _appRepo.CandidatesToReturn = ([app], 1);

        var result = await CreateHandler().HandleAsync(new GetJobCandidatesQuery { JobId = job.Id });

        var candidate = Assert.Single(result.Value.Items);
        Assert.Equal(expectedStatus, Assert.Single(candidate.CriteriaResults).MatchStatus);
        Assert.Equal((decimal)expectedOverall, candidate.AiMatchPercentage);
        Assert.Equal(expectedRecommendation, candidate.AiScreeningRecommendation);
        Assert.Equal(CriteriaMatchStatus.NoMatch, stored.MatchStatus);
        Assert.Equal(50m, stored.MatchPercentage);
    }

    [Theory]
    [InlineData(CriteriaMatchStatus.Unknown)]
    [InlineData(null)]
    public async Task HandleAsync_ReportsRequiredCriteriaWithoutEvidenceAsNeedingVerification(
        CriteriaMatchStatus? status)
    {
        var job = CreateSampleJob();
        _jobRepo.JobToReturn = job;
        var app = CreateApplication(1, job.Id, 1, "seeker_1", ApplicationStatus.Pending);
        app.AiScreeningTask = new AiScreeningTask { Status = AiScreeningTaskStatus.Completed };
        app.ApplicationCriteriaResults =
        [
            new() { CriterionId = 2, MatchStatus = CriteriaMatchStatus.Match, MatchPercentage = 100m }
        ];
        if (status.HasValue)
            app.ApplicationCriteriaResults.Add(new() { CriterionId = 1, MatchStatus = status.Value });
        _appRepo.CandidatesToReturn = (new[] { app }, 1);

        var result = await CreateHandler().HandleAsync(new GetJobCandidatesQuery { JobId = job.Id });

        var candidate = Assert.Single(result.Value.Items);
        Assert.Equal(status.HasValue ? (decimal?)33.33m : null, candidate.AiMatchPercentage);
        Assert.Equal("NEEDS_VERIFICATION", candidate.AiScreeningRecommendation);
    }

    [Fact]
    public async Task HandleAsync_ShouldSetAiScreeningStatusToNotRequired_WhenJobHasNoCandidateCriteria()
    {
        // Arrange
        var job = CreateSampleJob();
        job.JobCandidateCriteria.Clear(); // Không có tiêu chí nào
        var app = CreateApplication(10, job.Id, 1, "seeker_10", ApplicationStatus.Pending);
        app.JobTimeSlot = job.JobTimeSlots.First();

        _jobRepo.JobToReturn = job;
        _appRepo.CandidatesToReturn = (new List<ApplicationEntity> { app }, 1);
        _appRepo.ReputationStatsToReturn = new Dictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>();

        var handler = CreateHandler();
        var query = new GetJobCandidatesQuery { JobId = 100 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        var candidate = result.Value.Items.First();
        Assert.Equal("NOT_REQUIRED", candidate.AiScreeningStatus);
        Assert.Equal(0, candidate.TotalCriteriaCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldFallbackToUsername_WhenFullNameIsNull()
    {
        // Arrange
        var job = CreateSampleJob();
        var app = CreateApplication(20, job.Id, 1, "seeker_20", ApplicationStatus.Pending);
        app.JobSeeker.User.FullName = null; // FullName null
        app.JobSeeker.User.Username = "fallback_username_20";
        app.JobTimeSlot = job.JobTimeSlots.First();

        _jobRepo.JobToReturn = job;
        _appRepo.CandidatesToReturn = (new List<ApplicationEntity> { app }, 1);
        _appRepo.ReputationStatsToReturn = new Dictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>();

        var handler = CreateHandler();
        var query = new GetJobCandidatesQuery { JobId = 100 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("fallback_username_20", result.Value.Items.First().FullName);
    }

    // =========================================================================
    // 7. KIỂM THỬ CHUYỂN TIẾP CANCELLATION TOKEN & THAM SỐ LỌC REPOSITORY
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldForwardFiltersAndCancellationTokenToRepositories()
    {
        // Arrange
        _jobRepo.JobToReturn = CreateSampleJob();
        _appRepo.CandidatesToReturn = (Array.Empty<ApplicationEntity>(), 0);

        var handler = CreateHandler();
        var query = new GetJobCandidatesQuery
        {
            JobId = 100,
            JobTimeSlotId = 2,
            Status = ApplicationStatus.Offered,
            Keyword = "pha chế",
            PageNumber = 2,
            PageSize = 20
        };

        using var cts = new CancellationTokenSource();

        // Act
        var result = await handler.HandleAsync(query, cts.Token);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(100, _appRepo.CapturedJobId);
        Assert.Equal(2, _appRepo.CapturedJobTimeSlotId);
        Assert.Equal(ApplicationStatus.Offered, _appRepo.CapturedStatus);
        Assert.Equal("pha chế", _appRepo.CapturedKeyword);
        Assert.Equal(2, _appRepo.CapturedPageNumber);
        Assert.Equal(20, _appRepo.CapturedPageSize);
        Assert.Equal(cts.Token, _appRepo.CapturedCancellationToken);
        Assert.Equal(cts.Token, _jobRepo.CapturedCancellationToken);
    }

    // =========================================================================
    // TASK 10.04 (UC-51 & BR-29): FILTER CANDIDATES BY CRITERIA USING AI
    // =========================================================================

    [Theory]
    [InlineData("XOR")]
    [InlineData("NOT")]
    [InlineData("INVALID")]
    public async Task HandleAsync_ShouldThrowAppException_WhenMatchModeIsInvalid(string invalidMatchMode)
    {
        var handler = CreateHandler();
        var job = CreateSampleJob();
        _jobRepo.JobToReturn = job;

        var query = new GetJobCandidatesQuery
        {
            JobId = job.Id,
            MatchMode = invalidMatchMode
        };

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(query));
        Assert.Equal(ErrorCode.InvalidAiMatchFilterMode.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenMatchedCriterionIdDoesNotExistInJob()
    {
        var handler = CreateHandler();
        var job = CreateSampleJob(); // Criteria Ids: 1, 2
        _jobRepo.JobToReturn = job;

        var query = new GetJobCandidatesQuery
        {
            JobId = job.Id,
            MatchedCriterionIds = new List<long> { 1, 999 } // 999 does not exist in job
        };

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(query));
        Assert.Equal(ErrorCode.JobCriterionNotFound.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ShouldPassAiScreeningStatusToRepository_WhenProvided()
    {
        var handler = CreateHandler();
        var job = CreateSampleJob();
        _jobRepo.JobToReturn = job;
        _appRepo.CandidatesToReturn = (new List<ApplicationEntity>(), 0);

        var query = new GetJobCandidatesQuery
        {
            JobId = job.Id,
            AiScreeningStatus = AiScreeningTaskStatus.Completed
        };

        var result = await handler.HandleAsync(query);

        Assert.True(result.IsSuccess);
        Assert.Equal(AiScreeningTaskStatus.Completed, _appRepo.CapturedAiScreeningStatus);
    }

    [Theory]
    [InlineData("OR")]
    [InlineData("or")]
    [InlineData(" Or ")]
    public async Task HandleAsync_ShouldPassOrModeToRepository_WhenMatchModeIsOr(string matchMode)
    {
        var handler = CreateHandler();
        var job = CreateSampleJob();
        _jobRepo.JobToReturn = job;
        _appRepo.CandidatesToReturn = (new List<ApplicationEntity>(), 0);

        var query = new GetJobCandidatesQuery
        {
            JobId = job.Id,
            MatchedCriterionIds = new List<long> { 1 },
            MatchMode = matchMode
        };

        var result = await handler.HandleAsync(query);

        Assert.True(result.IsSuccess);
        Assert.False(_appRepo.CapturedMatchAllCriteria);
    }

    [Theory]
    [InlineData("AND")]
    [InlineData("and")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_ShouldPassAndModeToRepository_WhenMatchModeIsAndOrDefault(string? matchMode)
    {
        var handler = CreateHandler();
        var job = CreateSampleJob();
        _jobRepo.JobToReturn = job;
        _appRepo.CandidatesToReturn = (new List<ApplicationEntity>(), 0);

        var query = new GetJobCandidatesQuery
        {
            JobId = job.Id,
            MatchedCriterionIds = new List<long> { 1 },
            MatchMode = matchMode
        };

        var result = await handler.HandleAsync(query);

        Assert.True(result.IsSuccess);
        Assert.True(_appRepo.CapturedMatchAllCriteria);
    }

    [Fact]
    public async Task HandleAsync_ShouldIncludeRequiredCriteria_WhenOnlyRequiredCriteriaMatchedIsTrue()
    {
        var handler = CreateHandler();
        var job = CreateSampleJob(); // Criterion 1 is IsRequired = true, Criterion 2 is IsRequired = false
        _jobRepo.JobToReturn = job;
        _appRepo.CandidatesToReturn = (new List<ApplicationEntity>(), 0);

        var query = new GetJobCandidatesQuery
        {
            JobId = job.Id,
            OnlyRequiredCriteriaMatched = true
        };

        var result = await handler.HandleAsync(query);

        Assert.True(result.IsSuccess);
        Assert.NotNull(_appRepo.CapturedMatchedCriterionIds);
        Assert.Contains(1L, _appRepo.CapturedMatchedCriterionIds);
        Assert.DoesNotContain(2L, _appRepo.CapturedMatchedCriterionIds);
    }

    [Fact]
    public async Task HandleAsync_ShouldLeaveRecruiterCriteriaOutOfTheFilterTheScoreAndTheBadges()
    {
        var handler = CreateHandler();
        var job = CreateSampleJob();
        job.JobCandidateCriteria.Add(new JobCandidateCriterion
        {
            Id = 99, JobId = job.Id, CriterionName = "Giới tính", CriterionValue = "Nữ", IsRequired = true
        });
        _jobRepo.JobToReturn = job;
        var app = CreateApplication(1, job.Id, 1, "seeker_1", ApplicationStatus.Pending);
        // Saved by the AI before gender was left to the recruiter.
        app.ApplicationCriteriaResults.Add(new ApplicationCriteriaResult
        {
            ApplicationId = 1, CriterionId = 99, MatchStatus = CriteriaMatchStatus.Match, MatchPercentage = 100m
        });
        _appRepo.CandidatesToReturn = (new List<ApplicationEntity> { app }, 1);

        var result = await handler.HandleAsync(new GetJobCandidatesQuery
        {
            JobId = job.Id, OnlyRequiredCriteriaMatched = true
        });

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain(99L, _appRepo.CapturedMatchedCriterionIds!);
        Assert.Equal([99L], _appRepo.CapturedUnscoredCriterionIds);
        var candidate = Assert.Single(result.Value.Items);
        var gender = candidate.CriteriaResults.Single(badge => badge.CriterionId == 99);
        Assert.Equal(("UNKNOWN", "RECRUITER"), (gender.MatchStatus, gender.EvaluatedBy));
        Assert.All(candidate.CriteriaResults.Where(badge => badge.CriterionId != 99), badge => Assert.Equal("AI", badge.EvaluatedBy));
        Assert.Equal(job.JobCandidateCriteria.Count - 1, candidate.TotalCriteriaCount);
        Assert.Equal(0, candidate.MatchedCriteriaCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldIgnoreAFilterOnACriterionLeftToTheRecruiter()
    {
        var handler = CreateHandler();
        var job = CreateSampleJob();
        job.JobCandidateCriteria.Add(new JobCandidateCriterion
        {
            Id = 99, JobId = job.Id, CriterionName = "Giới tính", CriterionValue = "Nữ"
        });
        _jobRepo.JobToReturn = job;
        _appRepo.CandidatesToReturn = (new List<ApplicationEntity>(), 0);

        var result = await handler.HandleAsync(new GetJobCandidatesQuery
        {
            JobId = job.Id, MatchedCriterionIds = new List<long> { 1, 99 }
        });

        Assert.True(result.IsSuccess);
        Assert.Equal([1L], _appRepo.CapturedMatchedCriterionIds);
    }

    [Fact]
    public async Task HandleAsync_ShouldCombineMatchedCriterionIdsAndRequiredCriteria_WithoutDuplicates()
    {
        var handler = CreateHandler();
        var job = CreateSampleJob(); // Criterion 1 (IsRequired = true), Criterion 2 (IsRequired = false)
        _jobRepo.JobToReturn = job;
        _appRepo.CandidatesToReturn = (new List<ApplicationEntity>(), 0);

        var query = new GetJobCandidatesQuery
        {
            JobId = job.Id,
            MatchedCriterionIds = new List<long> { 1, 2 },
            OnlyRequiredCriteriaMatched = true
        };

        var result = await handler.HandleAsync(query);

        Assert.True(result.IsSuccess);
        Assert.NotNull(_appRepo.CapturedMatchedCriterionIds);
        Assert.Equal(2, _appRepo.CapturedMatchedCriterionIds.Count);
        Assert.Contains(1L, _appRepo.CapturedMatchedCriterionIds);
        Assert.Contains(2L, _appRepo.CapturedMatchedCriterionIds);
    }

    [Fact]
    public async Task HandleAsync_ShouldMapCriteriaBadgesCorrectly_IncludingMatchNoMatchUnknownAndUnprocessed()
    {
        var handler = CreateHandler();
        var job = new Job
        {
            Id = 100,
            RecruiterId = "recruiter_test_1",
            Title = "Lap trinh vien C#",
            JobTimeSlots = new List<JobTimeSlot>(),
            JobCandidateCriteria = new List<JobCandidateCriterion>
            {
                new() { Id = 10, JobId = 100, CriterionName = "C# / .NET", IsRequired = true },
                new() { Id = 20, JobId = 100, CriterionName = "SQL", IsRequired = true },
                new() { Id = 30, JobId = 100, CriterionName = "Docker", IsRequired = false },
                new() { Id = 40, JobId = 100, CriterionName = "Giao tiep", IsRequired = false }
            }
        };
        _jobRepo.JobToReturn = job;

        var app = CreateApplication(1, job.Id, 1, "seeker_1", ApplicationStatus.Pending);
        app.AiScreeningTask = new AiScreeningTask { Id = 1, ApplicationId = 1, Status = AiScreeningTaskStatus.Completed };
        app.ApplicationCriteriaResults = new List<ApplicationCriteriaResult>
        {
            new() { Id = 101, ApplicationId = 1, CriterionId = 10, MatchStatus = CriteriaMatchStatus.Match },
            new() { Id = 102, ApplicationId = 1, CriterionId = 20, MatchStatus = CriteriaMatchStatus.NoMatch },
            new() { Id = 103, ApplicationId = 1, CriterionId = 30, MatchStatus = CriteriaMatchStatus.Unknown }
            // CriterionId 40 has no record -> UNPROCESSED
        };

        _appRepo.CandidatesToReturn = (new List<ApplicationEntity> { app }, 1);

        var query = new GetJobCandidatesQuery { JobId = job.Id };
        var result = await handler.HandleAsync(query);

        Assert.True(result.IsSuccess);
        var candidate = Assert.Single(result.Value.Items);
        Assert.Equal(4, candidate.CriteriaResults.Count);
        Assert.Equal("COMPLETED", candidate.AiScreeningStatus);
        Assert.Equal(0m, candidate.AiMatchPercentage);
        Assert.Equal("REQUIRED_CRITERIA_NOT_MET", candidate.AiScreeningRecommendation);
        Assert.Equal(1, candidate.MatchedCriteriaCount);
        Assert.Equal(4, candidate.TotalCriteriaCount);

        var badge10 = candidate.CriteriaResults.First(b => b.CriterionId == 10);
        Assert.Equal("MATCH", badge10.MatchStatus);
        Assert.True(badge10.IsRequired);
        Assert.Equal("C# / .NET", badge10.CriterionName);

        var badge20 = candidate.CriteriaResults.First(b => b.CriterionId == 20);
        Assert.Equal("NO_MATCH", badge20.MatchStatus);
        Assert.True(badge20.IsRequired);

        var badge30 = candidate.CriteriaResults.First(b => b.CriterionId == 30);
        Assert.Equal("UNKNOWN", badge30.MatchStatus);
        Assert.False(badge30.IsRequired);

        var badge40 = candidate.CriteriaResults.First(b => b.CriterionId == 40);
        Assert.Equal("UNPROCESSED", badge40.MatchStatus);
        Assert.False(badge40.IsRequired);
    }

    [Fact]
    public async Task HandleAsync_ShouldSetAiStatusToNotRequired_WhenJobHasNoCriteria()
    {
        var handler = CreateHandler();
        var job = CreateSampleJob();
        job.JobCandidateCriteria = new List<JobCandidateCriterion>(); // No criteria
        _jobRepo.JobToReturn = job;

        var app = CreateApplication(1, job.Id, 1, "seeker_1", ApplicationStatus.Pending);
        _appRepo.CandidatesToReturn = (new List<ApplicationEntity> { app }, 1);

        var query = new GetJobCandidatesQuery { JobId = job.Id };
        var result = await handler.HandleAsync(query);

        Assert.True(result.IsSuccess);
        var candidate = Assert.Single(result.Value.Items);
        Assert.Equal("NOT_REQUIRED", candidate.AiScreeningStatus);
        Assert.Equal(0, candidate.TotalCriteriaCount);
        Assert.Empty(candidate.CriteriaResults);
    }

    [Fact]
    public async Task HandleAsync_ShouldSetAiStatusToPending_WhenAiTaskIsNullButJobHasCriteria()
    {
        var handler = CreateHandler();
        var job = CreateSampleJob();
        _jobRepo.JobToReturn = job;

        var app = CreateApplication(1, job.Id, 1, "seeker_1", ApplicationStatus.Pending);
        app.AiScreeningTask = null; // No task
        app.AiConsentAtUtc = DateTime.UtcNow;
        _appRepo.CandidatesToReturn = (new List<ApplicationEntity> { app }, 1);

        var query = new GetJobCandidatesQuery { JobId = job.Id };
        var result = await handler.HandleAsync(query);

        Assert.True(result.IsSuccess);
        var candidate = Assert.Single(result.Value.Items);
        Assert.Equal("PENDING", candidate.AiScreeningStatus);
    }

    [Fact]
    public async Task HandleAsync_ShouldExcludeRequiredIdsFromOrFilter_WhenOnlyRequiredCriteriaMatchedAndOrMode()
    {
        var handler = CreateHandler();
        var job = CreateSampleJob(); // Criterion 1 (IsRequired = true), Criterion 2 (IsRequired = false)
        _jobRepo.JobToReturn = job;
        _appRepo.CandidatesToReturn = (new List<ApplicationEntity>(), 0);

        var query = new GetJobCandidatesQuery
        {
            JobId = job.Id,
            MatchedCriterionIds = new List<long> { 1, 2 },
            OnlyRequiredCriteriaMatched = true,
            MatchMode = "OR"
        };

        var result = await handler.HandleAsync(query);

        Assert.True(result.IsSuccess);
        Assert.False(_appRepo.CapturedMatchAllCriteria);
        Assert.NotNull(_appRepo.CapturedMatchedCriterionIds);
        Assert.Equal(new[] { 2L }, _appRepo.CapturedMatchedCriterionIds);
        Assert.NotNull(_appRepo.CapturedRequiredCriterionIds);
        Assert.Equal(new[] { 1L }, _appRepo.CapturedRequiredCriterionIds);
    }

    [Fact]
    public async Task HandleAsync_ShouldUseAndRequiredCriteriaOnly_WhenOnlyRequiredAndOrModeWithOnlyRequiredSelected()
    {
        var handler = CreateHandler();
        var job = CreateSampleJob(); // Criterion 1 (IsRequired = true), Criterion 2 (IsRequired = false)
        _jobRepo.JobToReturn = job;
        _appRepo.CandidatesToReturn = (new List<ApplicationEntity>(), 0);

        var query = new GetJobCandidatesQuery
        {
            JobId = job.Id,
            MatchedCriterionIds = new List<long> { 1 },
            OnlyRequiredCriteriaMatched = true,
            MatchMode = "OR"
        };

        var result = await handler.HandleAsync(query);

        Assert.True(result.IsSuccess);
        Assert.True(_appRepo.CapturedMatchAllCriteria);
        Assert.NotNull(_appRepo.CapturedMatchedCriterionIds);
        Assert.Equal(new[] { 1L }, _appRepo.CapturedMatchedCriterionIds);
        Assert.Null(_appRepo.CapturedRequiredCriterionIds);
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
        public CancellationToken CapturedCancellationToken { get; private set; }

        public Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default)
        {
            CapturedCancellationToken = cancellationToken;
            return Task.FromResult(JobToReturn);
        }

        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult(JobToReturn);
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
        public (IReadOnlyList<ApplicationEntity> Items, int TotalCount) CandidatesToReturn { get; set; }
        public IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)> ReputationStatsToReturn { get; set; }
            = new Dictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>();

        public long CapturedJobId { get; private set; }
        public long? CapturedJobTimeSlotId { get; private set; }
        public long? CapturedJobRecurringShiftId { get; private set; }
        public ApplicationStatus? CapturedStatus { get; private set; }
        public string? CapturedKeyword { get; private set; }
        public IReadOnlyCollection<long>? CapturedMatchedCriterionIds { get; private set; }
        public IReadOnlyCollection<long>? CapturedRequiredCriterionIds { get; private set; }
        public bool CapturedMatchAllCriteria { get; private set; }
        public AiScreeningTaskStatus? CapturedAiScreeningStatus { get; private set; }
        public int CapturedPageNumber { get; private set; }
        public int CapturedPageSize { get; private set; }
        public CancellationToken CapturedCancellationToken { get; private set; }
        public IReadOnlyCollection<long>? CapturedUnscoredCriterionIds { get; private set; }

        public Task<(IReadOnlyList<ApplicationEntity> Items, int TotalCount)> GetJobCandidatesPagedAsync(
            long jobId, long? jobTimeSlotId, ApplicationStatus? status, string? keyword,
            IReadOnlyCollection<long>? matchedCriterionIds, bool matchAllCriteria, AiScreeningTaskStatus? aiScreeningStatus,
            int pageNumber, int pageSize, CancellationToken cancellationToken, long? jobRecurringShiftId,
            IReadOnlyCollection<long>? requiredCriterionIds, RecruiterCandidateSort sort,
            CandidateScoringSettings? scoringSettings, IReadOnlyCollection<long> generalCriterionIds,
            IReadOnlyCollection<long>? unscoredCriterionIds = null)
        {
            CapturedUnscoredCriterionIds = unscoredCriterionIds;
            return GetJobCandidatesPagedAsync(jobId, jobTimeSlotId, status, keyword, matchedCriterionIds, matchAllCriteria,
                aiScreeningStatus, pageNumber, pageSize, cancellationToken, jobRecurringShiftId, requiredCriterionIds);
        }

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
            CancellationToken cancellationToken,
            long? jobRecurringShiftId)
        {
            return GetJobCandidatesPagedAsync(
                jobId,
                jobTimeSlotId,
                status,
                keyword,
                matchedCriterionIds,
                matchAllCriteria,
                aiScreeningStatus,
                pageNumber,
                pageSize,
                cancellationToken,
                jobRecurringShiftId,
                requiredCriterionIds: null);
        }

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
            CancellationToken cancellationToken,
            long? jobRecurringShiftId,
            IReadOnlyCollection<long>? requiredCriterionIds)
        {
            CapturedJobId = jobId;
            CapturedJobTimeSlotId = jobTimeSlotId;
            CapturedJobRecurringShiftId = jobRecurringShiftId;
            CapturedStatus = status;
            CapturedKeyword = keyword;
            CapturedMatchedCriterionIds = matchedCriterionIds;
            CapturedRequiredCriterionIds = requiredCriterionIds;
            CapturedMatchAllCriteria = matchAllCriteria;
            CapturedAiScreeningStatus = aiScreeningStatus;
            CapturedPageNumber = pageNumber;
            CapturedPageSize = pageSize;
            CapturedCancellationToken = cancellationToken;

            return Task.FromResult(CandidatesToReturn);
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
        public Task<ApplicationEntity?> GetCandidateApplicationDetailAsync(long jobId, long applicationId, CancellationToken cancellationToken = default) => Task.FromResult<ApplicationEntity?>(null);
    }
}
