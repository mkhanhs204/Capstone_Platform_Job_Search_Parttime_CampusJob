using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobDetail;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;
using Xunit;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class GetRecruiterJobDetailHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobRepository _jobRepo = new();

    [Fact]
    public async Task HandleAsync_ReturnsOrderedRecurringGroupsWithCapacity()
    {
        var start = new DateOnly(2026, 12, 1);
        var confirmed = CreateApplication(1, ApplicationStatus.Confirmed);
        var offered = CreateApplication(2, ApplicationStatus.Offered, DateTime.UtcNow.AddHours(1));
        var pending = CreateApplication(3, ApplicationStatus.Pending);
        _jobRepo.JobToReturn = new Job
        {
            Id = 100, RecruiterId = "recruiter_test_1", JobType = JobType.RecurringParttime,
            Applications = [confirmed, offered, pending],
            RecurringShifts =
            [
                new() { Id = 2, StartDate = start, StartTime = TimeSpan.FromHours(14) },
                new()
                {
                    Id = 1, JobId = 100, ShiftName = "Ca sáng", DaysOfWeek = "[1,3]",
                    StartDate = start, EndDate = start.AddDays(20),
                    StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12),
                    Vacancies = 3, Applications = [confirmed, offered, pending]
                }
            ]
        };

        var result = await CreateHandler().HandleAsync(new GetRecruiterJobDetailQuery { JobId = 100 });

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.TotalConfirmed);
        Assert.Collection(result.Value.RecurringShifts,
            morning =>
            {
                Assert.Equal("Ca sáng", morning.ShiftName);
                Assert.Equal((start, start.AddDays(20), 1, 1, 1, 3),
                    (morning.StartDate, morning.EndDate, morning.ConfirmedCount, morning.ActiveOfferedCount,
                        morning.AvailableVacancies, morning.TotalApplications));
            },
            afternoon => Assert.Equal(2L, afternoon.Id));
    }

    private GetRecruiterJobDetailHandler CreateHandler()
    {
        return new GetRecruiterJobDetailHandler(_currentUser, _jobRepo);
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

    // =========================================================================
    // 1. KIỂM THỬ XÁC THỰC NGƯỜI DÙNG (AUTHENTICATION)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenUserIsNotAuthenticated()
    {
        // Arrange
        _currentUser.IsAuthenticated = false;
        var handler = CreateHandler();
        var query = new GetRecruiterJobDetailQuery { JobId = 100 };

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
        var query = new GetRecruiterJobDetailQuery { JobId = 100 };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(query));
        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
    }

    // =========================================================================
    // 2. KIỂM THỬ TỒN TẠI TÀI NGUYÊN (RESOURCE EXISTENCE - 404 NOT FOUND)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobNotFound()
    {
        // Arrange
        _jobRepo.JobToReturn = null;
        var handler = CreateHandler();
        var query = new GetRecruiterJobDetailQuery { JobId = 999 };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(query));
        Assert.Equal(ErrorCode.JobNotFound, ex.ErrorCode);
    }

    // =========================================================================
    // 3. KIỂM THỬ QUYỀN SỞ HỮU TÀI NGUYÊN (RESOURCE OWNERSHIP - 403 FORBIDDEN)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobBelongsToAnotherRecruiter()
    {
        // Arrange
        _currentUser.UserId = "recruiter_owner_1";
        _jobRepo.JobToReturn = new Job
        {
            Id = 100,
            RecruiterId = "other_recruiter_2" // Khác chủ sở hữu
        };
        var handler = CreateHandler();
        var query = new GetRecruiterJobDetailQuery { JobId = 100 };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(query));
        Assert.Equal(ErrorCode.JobForbidden, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldSucceed_WhenRecruiterIdMatchesCaseInsensitively()
    {
        // Arrange
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = new Job
        {
            Id = 100,
            RecruiterId = "RECRUITER_TEST_1", // Khác chữ hoa thường
            JobTimeSlots = new List<JobTimeSlot>(),
            JobCandidateCriteria = new List<JobCandidateCriterion>()
        };
        var handler = CreateHandler();
        var query = new GetRecruiterJobDetailQuery { JobId = 100 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(100, result.Value.Id);
    }

    // =========================================================================
    // 4. KIỂM THỬ MAPPING CHI TIẾT & TỌA ĐỘ GPS (DTO MAPPING & COORDINATES)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldMapJobPropertiesAndCoordinatesCorrectly()
    {
        // Arrange
        _currentUser.UserId = "recruiter_1";
        var createdAt = DateTime.UtcNow.AddDays(-3);
        var expiredAt = DateTime.UtcNow.AddDays(7);
        // Trong NetTopologySuite SRID 4326: new Point(X, Y) với X = Longitude, Y = Latitude
        var locationPoint = new Point(106.8099, 10.8412) { SRID = 4326 };

        _jobRepo.JobToReturn = new Job
        {
            Id = 501,
            RecruiterId = "recruiter_1",
            CategoryId = 2,
            Category = new Category { Id = 2, Name = "F&B / Phục vụ" },
            Title = "Nhân viên pha chế cà phê",
            Description = "Pha chế và chuẩn bị đồ uống ca sáng",
            Requirements = "Nhanh nhẹn, đúng giờ",
            Urgent = true,
            Address = "123 Lê Văn Việt, TP Thủ Đức",
            Location = locationPoint,
            Salary = 35000,
            Status = JobStatus.Open,
            IsHidden = false,
            AiModerationStatus = JobAiModerationStatus.Approved,
            AiConfidenceScore = 0.95m,
            ManagerModerationStatus = JobManagerModerationStatus.Approved,
            CreatedAtUtc = createdAt,
            ExpiredAtUtc = expiredAt,
            JobTimeSlots = new List<JobTimeSlot>(),
            JobCandidateCriteria = new List<JobCandidateCriterion>()
        };

        var handler = CreateHandler();
        var query = new GetRecruiterJobDetailQuery { JobId = 501 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        var dto = result.Value;

        Assert.Equal(501, dto.Id);
        Assert.Equal("recruiter_1", dto.RecruiterId);
        Assert.Equal(2, dto.CategoryId);
        Assert.Equal("F&B / Phục vụ", dto.CategoryName);
        Assert.Equal("Nhân viên pha chế cà phê", dto.Title);
        Assert.Equal("Pha chế và chuẩn bị đồ uống ca sáng", dto.Description);
        Assert.Equal("Nhanh nhẹn, đúng giờ", dto.Requirements);
        Assert.True(dto.Urgent);
        Assert.Equal("123 Lê Văn Việt, TP Thủ Đức", dto.Address);
        Assert.Equal(10.8412, dto.Latitude);  // Y là Latitude
        Assert.Equal(106.8099, dto.Longitude); // X là Longitude
        Assert.Equal(35000, dto.Salary);
        Assert.Equal(JobStatus.Open, dto.Status);
        Assert.False(dto.IsHidden);
        Assert.Equal(JobAiModerationStatus.Approved, dto.AiModerationStatus);
        Assert.Equal(0.95m, dto.AiConfidenceScore);
        Assert.Equal(JobManagerModerationStatus.Approved, dto.ManagerModerationStatus);
        Assert.Equal(createdAt, dto.CreatedAtUtc);
        Assert.Equal(expiredAt, dto.ExpiredAtUtc);
    }

    [Fact]
    public async Task HandleAsync_ShouldMapLocationSourceAndDualAdminMetadataCorrectly()
    {
        _currentUser.UserId = "recruiter_1";
        var confirmedAt = new DateTime(2026, 11, 25, 10, 30, 0, DateTimeKind.Unspecified);
        _jobRepo.JobToReturn = new Job
        {
            Id = 505,
            RecruiterId = "recruiter_1",
            CategoryId = 1,
            Category = new Category { Id = 1, Name = "F&B" },
            Title = "Pha chế Hòa Lạc",
            Address = "Đại học FPT Hòa Lạc, Hà Nội",
            Location = new Point(105.5253, 21.0134) { SRID = 4326 },
            LocationSource = JobLocationSource.RecruiterConfirmedPin,
            LocationConfirmedAtUtc = confirmedAt,
            ProvinceCode = "01",
            WardCode = "00493",
            LegacyDistrictCode = "276",
            JobTimeSlots = new List<JobTimeSlot>(),
            JobCandidateCriteria = new List<JobCandidateCriterion>()
        };

        var result = await CreateHandler().HandleAsync(new GetRecruiterJobDetailQuery { JobId = 505 });

        Assert.True(result.IsSuccess);
        var dto = result.Value;
        Assert.Equal(JobLocationSource.RecruiterConfirmedPin, dto.LocationSource);
        Assert.NotNull(dto.LocationConfirmedAtUtc);
        Assert.Equal(DateTimeKind.Utc, dto.LocationConfirmedAtUtc!.Value.Kind);
        Assert.Equal("01", dto.ProvinceCode);
        Assert.Equal("00493", dto.WardCode);
        Assert.Equal("276", dto.LegacyDistrictCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldHandleNullLocationAndNullCategory_WithoutThrowing()
    {
        // Arrange
        _currentUser.UserId = "recruiter_1";
        _jobRepo.JobToReturn = new Job
        {
            Id = 502,
            RecruiterId = "recruiter_1",
            CategoryId = 3,
            Category = null!, // Null category
            Location = null!, // Null location
            Title = "Gia sư",
            Address = "Quận 9",
            Status = JobStatus.Draft,
            JobTimeSlots = new List<JobTimeSlot>(),
            JobCandidateCriteria = new List<JobCandidateCriterion>()
        };

        var handler = CreateHandler();
        var query = new GetRecruiterJobDetailQuery { JobId = 502 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        var dto = result.Value;
        Assert.Equal(0.0, dto.Latitude);
        Assert.Equal(0.0, dto.Longitude);
        Assert.Equal(string.Empty, dto.CategoryName);
    }

    // =========================================================================
    // 5. KIỂM THỬ THỐNG KÊ ĐƠN ỨNG TUYỂN TRÊN TỪNG CA LÀM (SHIFT APPLICATIONS)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldCorrectlyCalculateShiftApplicationStatistics()
    {
        // Arrange
        _currentUser.UserId = "recruiter_1";
        var nowUtc = DateTime.UtcNow;

        var shiftWithApplications = new JobTimeSlot
        {
            Id = 1,
            WorkDate = new DateOnly(2026, 11, 1),
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(12, 0, 0),
            Vacancies = 5,
            Applications = new List<ApplicationEntity>
            {
                // 1 đơn Confirmed
                CreateApplication(101, ApplicationStatus.Confirmed),
                // 1 đơn Completed (Cũng được tính vào ConfirmedCount - số chỗ đã chốt)
                CreateApplication(107, ApplicationStatus.Completed),
                // 1 đơn Offered không có hạn (Active)
                CreateApplication(102, ApplicationStatus.Offered, null),
                // 1 đơn Offered còn hạn ở tương lai (Active)
                CreateApplication(103, ApplicationStatus.Offered, nowUtc.AddHours(2)),
                // 1 đơn Offered đã hết hạn trong quá khứ (Expired -> Not Active)
                CreateApplication(104, ApplicationStatus.Offered, nowUtc.AddHours(-1)),
                // 1 đơn Pending (Chỉ tính vào TotalApplications)
                CreateApplication(105, ApplicationStatus.Pending),
                // 1 đơn Rejected (Chỉ tính vào TotalApplications)
                CreateApplication(106, ApplicationStatus.Rejected)
            }
        };

        var emptyShift = new JobTimeSlot
        {
            Id = 2,
            WorkDate = new DateOnly(2026, 11, 2),
            StartTime = new TimeSpan(13, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            Vacancies = 3,
            Applications = new List<ApplicationEntity>() // Chưa có đơn nào
        };

        _jobRepo.JobToReturn = new Job
        {
            Id = 200,
            RecruiterId = "recruiter_1",
            JobTimeSlots = new List<JobTimeSlot> { shiftWithApplications, emptyShift },
            JobCandidateCriteria = new List<JobCandidateCriterion>()
        };

        var handler = CreateHandler();
        var query = new GetRecruiterJobDetailQuery { JobId = 200 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Shifts.Count);

        var firstShift = result.Value.Shifts.First(s => s.Id == 1);
        Assert.Equal(7, firstShift.TotalApplications);
        Assert.Equal(2, firstShift.ConfirmedCount); // Đơn 101 (Confirmed) và 107 (Completed)
        Assert.Equal(2, firstShift.ActiveOfferedCount); // Đơn 102 và 103
        Assert.True(firstShift.HasApplications);

        var secondShift = result.Value.Shifts.First(s => s.Id == 2);
        Assert.Equal(0, secondShift.TotalApplications);
        Assert.Equal(0, secondShift.ConfirmedCount);
        Assert.Equal(0, secondShift.ActiveOfferedCount);
        Assert.False(secondShift.HasApplications);
    }

    // =========================================================================
    // 6. KIỂM THỬ SẮP XẾP CA LÀM, KỸ NĂNG VÀ TIÊU CHÍ (SORTING)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldSortShiftsByWorkDateThenStartTime()
    {
        // Arrange
        _currentUser.UserId = "recruiter_1";
        _jobRepo.JobToReturn = new Job
        {
            Id = 300,
            RecruiterId = "recruiter_1",
            JobTimeSlots = new List<JobTimeSlot>
            {
                new() { Id = 1, WorkDate = new DateOnly(2026, 11, 5), StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0) },
                new() { Id = 2, WorkDate = new DateOnly(2026, 11, 3), StartTime = new TimeSpan(14, 0, 0), EndTime = new TimeSpan(18, 0, 0) },
                new() { Id = 3, WorkDate = new DateOnly(2026, 11, 3), StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0) }
            },
            JobCandidateCriteria = new List<JobCandidateCriterion>()
        };

        var handler = CreateHandler();
        var query = new GetRecruiterJobDetailQuery { JobId = 300 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        var orderedIds = result.Value.Shifts.Select(s => s.Id).ToList();
        // Thứ tự đúng: Ngày 03/11 08:00 (Id 3) -> Ngày 03/11 14:00 (Id 2) -> Ngày 05/11 08:00 (Id 1)
        Assert.Equal(new List<long> { 3, 2, 1 }, orderedIds);
    }

    [Fact]
    public async Task HandleAsync_ShouldSortCriteriaById()
    {
        // Arrange
        _currentUser.UserId = "recruiter_1";
        _jobRepo.JobToReturn = new Job
        {
            Id = 400,
            RecruiterId = "recruiter_1",
            JobTimeSlots = new List<JobTimeSlot>(),
            JobCandidateCriteria = new List<JobCandidateCriterion>
            {
                new() { Id = 9, CriterionName = "Ngoại hình", CriterionValue = "Ưa nhìn", IsRequired = false },
                new() { Id = 3, CriterionName = "Độ tuổi", CriterionValue = "18 - 25", IsRequired = true },
                new() { Id = 7, CriterionName = "Kinh nghiệm", CriterionValue = "6 tháng", IsRequired = true },
                new() { Id = 12, CriterionName = "Giới tính", CriterionValue = "Nữ", IsRequired = false }
            }
        };

        var handler = CreateHandler();
        var query = new GetRecruiterJobDetailQuery { JobId = 400 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);

        // Kiểm tra sắp xếp Criterion Id (3, 7, 9, 12)
        var criterionIds = result.Value.CandidateCriteria.Select(c => c.Id).ToList();
        Assert.Equal(new List<long> { 3, 7, 9, 12 }, criterionIds);
        Assert.Equal(["SYSTEM", "AI", "AI", "RECRUITER"], result.Value.CandidateCriteria.Select(c => c.EvaluatedBy));
    }

    [Fact]
    public async Task HandleAsync_ShouldForwardCancellationTokenToRepository()
    {
        // Arrange
        _currentUser.UserId = "recruiter_1";
        _jobRepo.JobToReturn = new Job
        {
            Id = 100,
            RecruiterId = "recruiter_1",
            JobTimeSlots = new List<JobTimeSlot>(),
            JobCandidateCriteria = new List<JobCandidateCriterion>()
        };

        var handler = CreateHandler();
        var query = new GetRecruiterJobDetailQuery { JobId = 100 };
        using var cts = new CancellationTokenSource();

        // Act
        var result = await handler.HandleAsync(query, cts.Token);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(cts.Token, _jobRepo.CapturedCancellationToken);
        Assert.Equal(100, _jobRepo.CapturedJobId);
    }

    [Theory]
    [InlineData(JobManagerModerationStatus.ChangesRequested, JobAiModerationStatus.Approved)]
    [InlineData(JobManagerModerationStatus.Rejected, JobAiModerationStatus.Approved)]
    [InlineData(JobManagerModerationStatus.NotRequired, JobAiModerationStatus.Flagged)]
    [InlineData(JobManagerModerationStatus.NotRequired, JobAiModerationStatus.Rejected)]
    public async Task HandleAsync_ShouldPopulateModerationReason_WhenJobIsFlaggedChangesRequestedOrRejected(
        JobManagerModerationStatus managerStatus,
        JobAiModerationStatus aiStatus)
    {
        _currentUser.UserId = "recruiter_1";
        _jobRepo.ModerationReasonToReturn = "Vui lòng bổ sung mô tả công việc rõ ràng hơn";
        _jobRepo.JobToReturn = new Job
        {
            Id = 601,
            RecruiterId = "recruiter_1",
            ManagerModerationStatus = managerStatus,
            AiModerationStatus = aiStatus,
            JobTimeSlots = new List<JobTimeSlot>(),
            JobCandidateCriteria = new List<JobCandidateCriterion>()
        };

        var result = await CreateHandler().HandleAsync(new GetRecruiterJobDetailQuery { JobId = 601 });

        Assert.True(result.IsSuccess);
        Assert.Equal("Vui lòng bổ sung mô tả công việc rõ ràng hơn", result.Value.ModerationReason);
        Assert.Equal(1, _jobRepo.ModerationReasonCallCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldLeaveModerationReasonNull_WhenJobIsApproved()
    {
        _currentUser.UserId = "recruiter_1";
        _jobRepo.ModerationReasonToReturn = "Old reason should not be fetched";
        _jobRepo.JobToReturn = new Job
        {
            Id = 602,
            RecruiterId = "recruiter_1",
            ManagerModerationStatus = JobManagerModerationStatus.Approved,
            AiModerationStatus = JobAiModerationStatus.Approved,
            JobTimeSlots = new List<JobTimeSlot>(),
            JobCandidateCriteria = new List<JobCandidateCriterion>()
        };

        var result = await CreateHandler().HandleAsync(new GetRecruiterJobDetailQuery { JobId = 602 });

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.ModerationReason);
        Assert.Equal(0, _jobRepo.ModerationReasonCallCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldTreatPendingJobWithChangesRequestedActionAsManagerResubmission_NotAiNote()
    {
        _currentUser.UserId = "recruiter_1";
        _jobRepo.LatestActionToReturn = new LatestJobModerationActionInfo(
            "Thông tin ca làm / địa điểm chưa cụ thể",
            "ChangesRequested",
            DateTime.UtcNow.AddMinutes(-10));
        _jobRepo.JobToReturn = new Job
        {
            Id = 603,
            RecruiterId = "recruiter_1",
            Status = JobStatus.Open,
            ManagerModerationStatus = JobManagerModerationStatus.Pending,
            AiModerationStatus = JobAiModerationStatus.Flagged,
            AiModerationResultJson = """{"Summary":"Phát hiện từ khóa nhạy cảm cần kiểm duyệt"}""",
            JobTimeSlots = new List<JobTimeSlot>(),
            JobCandidateCriteria = new List<JobCandidateCriterion>()
        };

        var result = await CreateHandler().HandleAsync(new GetRecruiterJobDetailQuery { JobId = 603 });

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsResubmittedAfterChangesRequested);
        Assert.Equal("MANAGER", result.Value.ModerationReasonSource);
        Assert.Equal("Thông tin ca làm / địa điểm chưa cụ thể", result.Value.ManagerModerationNote);
        Assert.Equal("Thông tin ca làm / địa điểm chưa cụ thể", result.Value.ModerationReason);
        Assert.Null(result.Value.AiModerationReason);
    }

    [Fact]
    public async Task HandleAsync_ShouldReturnAiSummary_WhenPendingJobIsFreshlyFlaggedByAi()
    {
        _currentUser.UserId = "recruiter_1";
        _jobRepo.LatestActionToReturn = null;
        _jobRepo.JobToReturn = new Job
        {
            Id = 604,
            RecruiterId = "recruiter_1",
            Status = JobStatus.Open,
            ManagerModerationStatus = JobManagerModerationStatus.Pending,
            AiModerationStatus = JobAiModerationStatus.Flagged,
            AiModerationResultJson = """{"Summary":"Nội dung có dấu hiệu yêu cầu đặt cọc."}""",
            JobTimeSlots = new List<JobTimeSlot>(),
            JobCandidateCriteria = new List<JobCandidateCriterion>()
        };

        var result = await CreateHandler().HandleAsync(new GetRecruiterJobDetailQuery { JobId = 604 });

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.IsResubmittedAfterChangesRequested);
        Assert.Equal("AI", result.Value.ModerationReasonSource);
        Assert.Equal("Nội dung có dấu hiệu yêu cầu đặt cọc.", result.Value.AiModerationReason);
        Assert.Equal("Nội dung có dấu hiệu yêu cầu đặt cọc.", result.Value.ModerationReason);
        Assert.Null(result.Value.ManagerModerationNote);
    }

    [Fact]
    public async Task HandleAsync_ShouldReturnAiSummary_NotStaleManagerNote_WhenApprovedJobIsLaterFlaggedByAi()
    {
        _currentUser.UserId = "recruiter_1";
        _jobRepo.LatestActionToReturn = new LatestJobModerationActionInfo(
            null,
            "Approved",
            DateTime.UtcNow.AddHours(-2));
        _jobRepo.JobToReturn = new Job
        {
            Id = 605,
            RecruiterId = "recruiter_1",
            Status = JobStatus.Open,
            ManagerModerationStatus = JobManagerModerationStatus.Pending,
            AiModerationStatus = JobAiModerationStatus.Flagged,
            AiModerationResultJson = """{"Summary":"Ảnh bìa chứa thông tin liên hệ ngoài hệ thống."}""",
            JobTimeSlots = new List<JobTimeSlot>(),
            JobCandidateCriteria = new List<JobCandidateCriterion>()
        };

        var result = await CreateHandler().HandleAsync(new GetRecruiterJobDetailQuery { JobId = 605 });

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.IsResubmittedAfterChangesRequested);
        Assert.Equal("AI", result.Value.ModerationReasonSource);
        Assert.Equal("Ảnh bìa chứa thông tin liên hệ ngoài hệ thống.", result.Value.AiModerationReason);
        Assert.Null(result.Value.ManagerModerationNote);
    }

    // =========================================================================
    // FAKE TEST DOUBLES (ĐẶT Ở CUỐI FILE THEO CHUẨN DỰ ÁN)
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
        public string? ModerationReasonToReturn { get; set; }
        public LatestJobModerationActionInfo? LatestActionToReturn { get; set; }
        public bool UseExplicitLatestAction { get; set; }
        public int ModerationReasonCallCount { get; private set; }
        public long CapturedJobId { get; private set; }
        public CancellationToken CapturedCancellationToken { get; private set; }

        public Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default)
        {
            CapturedJobId = id;
            CapturedCancellationToken = cancellationToken;
            return Task.FromResult(JobToReturn);
        }

        public Task<string?> GetLatestModerationReasonAsync(long jobId, CancellationToken cancellationToken = default)
        {
            ModerationReasonCallCount++;
            return Task.FromResult(ModerationReasonToReturn);
        }

        public Task<LatestJobModerationActionInfo?> GetLatestModerationActionAsync(long jobId, CancellationToken cancellationToken = default)
        {
            ModerationReasonCallCount++;
            if (LatestActionToReturn is not null || UseExplicitLatestAction)
                return Task.FromResult(LatestActionToReturn);

            return Task.FromResult(string.IsNullOrWhiteSpace(ModerationReasonToReturn)
                ? null
                : new LatestJobModerationActionInfo(ModerationReasonToReturn, null, DateTime.MinValue));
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
}
