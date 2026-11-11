using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class GetRecruiterJobsHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobRepository _jobRepo = new();

    [Fact]
    public async Task HandleAsync_UsesRecurringAndProjectVacanciesFromTheirOwnSchedules()
    {
        var deadline = new DateTime(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc);
        _jobRepo.JobsToReturn =
        [
            new Job { Id = 1, JobType = JobType.RecurringParttime, RecurringShifts = [new() { Vacancies = 2 }, new() { Vacancies = 4 }] },
            new Job { Id = 2, JobType = JobType.ProjectDeadline, Vacancies = 5, Deadline = deadline, IsRemote = true }
        ];
        _jobRepo.TotalCountToReturn = 2;

        var result = await CreateHandler().HandleAsync(new GetRecruiterJobsQuery());

        Assert.True(result.IsSuccess);
        Assert.Collection(result.Value.Items,
            recurring =>
            {
                Assert.Equal(JobType.RecurringParttime, recurring.JobType);
                Assert.Equal((2, 6), (recurring.TotalRecurringShifts, recurring.TotalVacancies));
            },
            project =>
            {
                Assert.Equal(JobType.ProjectDeadline, project.JobType);
                Assert.Equal(5, project.TotalVacancies);
                Assert.Equal(deadline, project.Deadline);
                Assert.True(project.IsRemote);
            });
    }

    private GetRecruiterJobsHandler CreateHandler()
    {
        return new GetRecruiterJobsHandler(_currentUser, _jobRepo);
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
        var query = new GetRecruiterJobsQuery();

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
        var query = new GetRecruiterJobsQuery();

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
        var handler = CreateHandler();
        var query = new GetRecruiterJobsQuery { PageNumber = invalidPageNumber, PageSize = 10 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(1, _jobRepo.CapturedPageNumber);
        Assert.Equal(1, result.Value.PageNumber);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-50)]
    public async Task HandleAsync_ShouldNormalizePageSizeToTen_WhenPageSizeIsZeroOrNegative(int invalidPageSize)
    {
        // Arrange
        var handler = CreateHandler();
        var query = new GetRecruiterJobsQuery { PageNumber = 1, PageSize = invalidPageSize };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(10, _jobRepo.CapturedPageSize);
        Assert.Equal(10, result.Value.PageSize);
    }

    [Theory]
    [InlineData(51)]
    [InlineData(100)]
    [InlineData(500)]
    public async Task HandleAsync_ShouldClampPageSizeToFifty_WhenPageSizeExceedsFifty(int largePageSize)
    {
        // Arrange
        var handler = CreateHandler();
        var query = new GetRecruiterJobsQuery { PageNumber = 1, PageSize = largePageSize };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(50, _jobRepo.CapturedPageSize);
        Assert.Equal(50, result.Value.PageSize);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(25)]
    [InlineData(50)]
    public async Task HandleAsync_ShouldPreservePageSize_WhenWithinValidRange(int validPageSize)
    {
        // Arrange
        var handler = CreateHandler();
        var query = new GetRecruiterJobsQuery { PageNumber = 2, PageSize = validPageSize };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(validPageSize, _jobRepo.CapturedPageSize);
        Assert.Equal(validPageSize, result.Value.PageSize);
        Assert.Equal(2, _jobRepo.CapturedPageNumber);
    }

    // =========================================================================
    // 3. KIỂM THỬ TRUYỀN THAM SỐ BỘ LỌC XUỐNG REPOSITORY (FILTER PASSING)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldPassAllFilterParametersToRepository()
    {
        // Arrange
        _currentUser.UserId = "recruiter_abc";
        var handler = CreateHandler();
        var query = new GetRecruiterJobsQuery
        {
            Keyword = "  gia su tieng anh  ",
            Status = JobStatus.Open,
            IsHidden = false,
            AiModerationStatus = JobAiModerationStatus.Approved,
            PageNumber = 3,
            PageSize = 20
        };
        using var cts = new CancellationTokenSource();

        // Act
        var result = await handler.HandleAsync(query, cts.Token);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("recruiter_abc", _jobRepo.CapturedRecruiterId);
        Assert.Equal(query.Keyword, _jobRepo.CapturedKeyword);
        Assert.Equal(JobStatus.Open, _jobRepo.CapturedStatus);
        Assert.False(_jobRepo.CapturedIsHidden);
        Assert.Equal(JobAiModerationStatus.Approved, _jobRepo.CapturedAiModerationStatus);
        Assert.Equal(3, _jobRepo.CapturedPageNumber);
        Assert.Equal(20, _jobRepo.CapturedPageSize);
        Assert.Equal(cts.Token, _jobRepo.CapturedCancellationToken);
    }

    // =========================================================================
    // 4. KIỂM THỬ TRẢ VỀ DANH SÁCH RỖNG (EMPTY RESULT)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldReturnEmptyPaginatedResult_WhenNoJobsMatchQuery()
    {
        // Arrange
        _jobRepo.JobsToReturn = new List<Job>();
        _jobRepo.TotalCountToReturn = 0;
        var handler = CreateHandler();
        var query = new GetRecruiterJobsQuery { PageNumber = 1, PageSize = 10 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
        Assert.Equal(0, result.Value.TotalCount);
        Assert.Equal(0, result.Value.TotalPages);
        Assert.False(result.Value.HasPreviousPage);
        Assert.False(result.Value.HasNextPage);
    }

    // =========================================================================
    // 5. KIỂM THỬ MAPPING CHI TIẾT TỪ ENTITY SANG DTO (DTO MAPPING)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldCorrectlyMapJobPropertiesToRecruiterJobSummaryDto()
    {
        // Arrange
        var createdAt = DateTime.UtcNow.AddDays(-2);
        var expiredAt = DateTime.UtcNow.AddDays(10);
        var job = new Job
        {
            Id = 1001,
            RecruiterId = "recruiter_1",
            CategoryId = 2,
            Category = new Category { Id = 2, Name = "F&B / Phục vụ" },
            Title = "Nhân viên pha chế cà phê",
            Urgent = true,
            Address = "123 Lê Văn Việt, TP Thủ Đức",
            Salary = 35000,
            Status = JobStatus.Open,
            IsHidden = false,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.Approved,
            CreatedAtUtc = createdAt,
            ExpiredAtUtc = expiredAt,
            JobTimeSlots = new List<JobTimeSlot>
            {
                new() { Id = 1, WorkDate = new DateOnly(2026, 11, 1), StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0), Vacancies = 2 },
                new() { Id = 2, WorkDate = new DateOnly(2026, 11, 2), StartTime = new TimeSpan(13, 0, 0), EndTime = new TimeSpan(17, 0, 0), Vacancies = 3 }
            },
            Applications = new List<ApplicationEntity>
            {
                new() { Id = 101 },
                new() { Id = 102 },
                new() { Id = 103 },
                new() { Id = 104 }
            }
        };

        _jobRepo.JobsToReturn = new List<Job> { job };
        _jobRepo.TotalCountToReturn = 1;
        var handler = CreateHandler();
        var query = new GetRecruiterJobsQuery { PageNumber = 1, PageSize = 10 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        var dto = result.Value.Items.First();

        Assert.Equal(1001, dto.Id);
        Assert.Equal(2, dto.CategoryId);
        Assert.Equal("F&B / Phục vụ", dto.CategoryName);
        Assert.Equal("Nhân viên pha chế cà phê", dto.Title);
        Assert.True(dto.Urgent);
        Assert.Equal("123 Lê Văn Việt, TP Thủ Đức", dto.Address);
        Assert.Equal(35000, dto.Salary);
        Assert.Equal(JobStatus.Open, dto.Status);
        Assert.False(dto.IsHidden);
        Assert.Equal(JobAiModerationStatus.Approved, dto.AiModerationStatus);
        Assert.Equal(JobManagerModerationStatus.Approved, dto.ManagerModerationStatus);
        Assert.Equal(createdAt, dto.CreatedAtUtc);
        Assert.Equal(expiredAt, dto.ExpiredAtUtc);
        Assert.Equal(2, dto.TotalShifts); // 2 ca làm
        Assert.Equal(5, dto.TotalVacancies); // 2 + 3 = 5 vacancies
        Assert.Equal(4, dto.TotalApplications); // 4 applications
    }

    [Fact]
    public async Task HandleAsync_ShouldHandleNullCategoryGracefully()
    {
        // Arrange
        var job = new Job
        {
            Id = 1002,
            RecruiterId = "recruiter_1",
            CategoryId = 99,
            Category = null!, // Category is null
            Title = "Gia sư",
            Address = "Quận 1",
            Status = JobStatus.Draft,
            JobTimeSlots = new List<JobTimeSlot>(),
            Applications = new List<ApplicationEntity>()
        };

        _jobRepo.JobsToReturn = new List<Job> { job };
        _jobRepo.TotalCountToReturn = 1;
        var handler = CreateHandler();
        var query = new GetRecruiterJobsQuery();

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        var dto = result.Value.Items.First();
        Assert.Equal(string.Empty, dto.CategoryName);
        Assert.Equal(0, dto.TotalShifts);
        Assert.Equal(0, dto.TotalVacancies);
        Assert.Equal(0, dto.TotalApplications);
    }

    [Fact]
    public async Task HandleAsync_ShouldReturnCorrectPaginationMetadata_ForMultiplePages()
    {
        // Arrange
        var jobs = Enumerable.Range(1, 10).Select(i => new Job
        {
            Id = i,
            RecruiterId = "recruiter_1",
            Title = $"Job {i}",
            Address = "Address",
            Status = JobStatus.Open,
            JobTimeSlots = new List<JobTimeSlot>(),
            Applications = new List<ApplicationEntity>()
        }).ToList();

        _jobRepo.JobsToReturn = jobs;
        _jobRepo.TotalCountToReturn = 25; // 25 total jobs with PageSize = 10 => 3 pages
        var handler = CreateHandler();
        var query = new GetRecruiterJobsQuery { PageNumber = 2, PageSize = 10 };

        // Act
        var result = await handler.HandleAsync(query);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(10, result.Value.Items.Count);
        Assert.Equal(25, result.Value.TotalCount);
        Assert.Equal(2, result.Value.PageNumber);
        Assert.Equal(10, result.Value.PageSize);
        Assert.Equal(3, result.Value.TotalPages);
        Assert.True(result.Value.HasPreviousPage);
        Assert.True(result.Value.HasNextPage);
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
        public List<Job> JobsToReturn { get; set; } = new();
        public int TotalCountToReturn { get; set; } = 0;

        public string? CapturedRecruiterId { get; private set; }
        public string? CapturedKeyword { get; private set; }
        public JobStatus? CapturedStatus { get; private set; }
        public bool? CapturedIsHidden { get; private set; }
        public JobAiModerationStatus? CapturedAiModerationStatus { get; private set; }
        public int CapturedPageNumber { get; private set; }
        public int CapturedPageSize { get; private set; }
        public CancellationToken CapturedCancellationToken { get; private set; }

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
            CapturedRecruiterId = recruiterId;
            CapturedKeyword = keyword;
            CapturedStatus = status;
            CapturedIsHidden = isHidden;
            CapturedAiModerationStatus = aiModerationStatus;
            CapturedPageNumber = pageNumber;
            CapturedPageSize = pageSize;
            CapturedCancellationToken = cancellationToken;

            return Task.FromResult<(IReadOnlyList<Job> Items, int TotalCount)>((JobsToReturn, TotalCountToReturn));
        }

        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult<Job?>(null);
        public Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default) => GetByIdAsync(id, cancellationToken);
        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> CategoryExistsAsync(int categoryId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<bool> AllSkillsExistAsync(IReadOnlyCollection<long> skillIds, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<IReadOnlyList<Job>> GetOverdueOpenJobsAsync(DateTime nowUtc, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
    }
}
