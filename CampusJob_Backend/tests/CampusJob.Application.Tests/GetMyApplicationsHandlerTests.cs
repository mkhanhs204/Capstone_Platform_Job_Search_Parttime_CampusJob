using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Applications.DTOs;
using CampusJob.Application.Features.Applications.Queries.GetMyApplications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class GetMyApplicationsHandlerTests
{
    [Fact]
    public async Task JobFilterIsAppliedBeforeCountingAndPagingAndIncludesWithdrawnOwnedRows()
    {
        var repository = new FakeApplicationRepository();
        for (var id = 1; id <= 55; id++)
            repository.Applications.Add(new ApplicationEntity { Id = id, JobSeekerId = "owner", JobId = 10 });
        repository.Applications[50].MoveToTestStatus(ApplicationStatus.Withdrawn);
        repository.Applications.Add(new ApplicationEntity { Id = 100, JobSeekerId = "other", JobId = 10 });
        repository.Applications.Add(new ApplicationEntity { Id = 101, JobSeekerId = "owner", JobId = 20 });
        var handler = new GetMyApplicationsHandler(repository, new FakeCurrentUser(true, "owner"));
        var page = (await handler.HandleAsync(new(2, 50, JobId: 10))).Value;
        Assert.Equal(55, page.TotalCount);
        Assert.Equal(new long[] { 51, 52, 53, 54, 55 }, page.Items.Select(item => item.Id));
        Assert.Equal(ApplicationStatus.Withdrawn, page.Items.First().Status);
        Assert.All(page.Items, item => Assert.Equal("owner", item.JobSeekerId));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task InvalidJobFilterIsRejectedBeforeRepositoryRead(long jobId)
    {
        var handler = new GetMyApplicationsHandler(null!, new FakeCurrentUser(true, "owner"));
        var error = await Assert.ThrowsAsync<CampusJob.Application.Common.Exceptions.AppException>(
            () => handler.HandleAsync(new(JobId: jobId)));
        Assert.Same(CampusJob.Application.Common.Exceptions.ErrorCode.ApplicationTargetInvalid, error.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_WhenApplicationsExist_ShouldMapAllFieldsIncludingJobAndRecruiter()
    {
        // Arrange
        const string seekerId = "seeker_test_123";
        var fakeRepo = new FakeApplicationRepository();

        var job = new Job
        {
            Id = 42,
            Title = "Nhân viên phục vụ part-time",
            Salary = 30000m,
            Recruiter = new Recruiter
            {
                Id = "recruiter_99",
                CompanyName = "The Coffee House Cầu Giấy"
            }
        };

        var timeSlot = new JobTimeSlot
        {
            Id = 101,
            JobId = 42,
            Job = job,
            WorkDate = new DateOnly(2026, 11, 15),
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(12, 0, 0)
        };

        var nowUtc = DateTime.UtcNow;
        var expiresUtc = nowUtc.AddHours(12);

        var app = new ApplicationEntity
        {
            Id = 1,
            JobSeekerId = seekerId,
            JobId = 42,
            JobTimeSlotId = 101,
            JobTimeSlot = timeSlot,
            StatusReason = "PENDING",
            AppliedAtUtc = nowUtc,
            OfferExpiresAtUtc = expiresUtc
        };
        app.ChangeStatus(ApplicationStatus.Offered);

        fakeRepo.Applications.Add(app);

        var currentUser = new FakeCurrentUser(true, seekerId);
        var handler = new GetMyApplicationsHandler(fakeRepo, currentUser);
        var query = new GetMyApplicationsQuery(1, 20);

        // Act
        var result = await handler.HandleAsync(query, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);

        var dto = result.Value.Items.First();
        Assert.Equal(1, dto.Id);
        Assert.Equal(seekerId, dto.JobSeekerId);
        Assert.Equal(42, dto.JobId);
        Assert.Equal(101, dto.JobTimeSlotId);
        Assert.Equal("Nhân viên phục vụ part-time", dto.JobTitle);
        Assert.Equal("The Coffee House Cầu Giấy", dto.RecruiterName);
        Assert.Equal(new DateOnly(2026, 11, 15), dto.WorkDate);
        Assert.Equal(new TimeSpan(8, 0, 0), dto.StartTime);
        Assert.Equal(new TimeSpan(12, 0, 0), dto.EndTime);
        Assert.Equal(30000m, dto.Salary);
        Assert.Equal(ApplicationStatus.Offered, dto.Status);
        Assert.Equal(nowUtc, dto.AppliedAtUtc);
        Assert.Equal(expiresUtc, dto.OfferExpiresAtUtc);
    }

    [Fact]
    public async Task HandleAsync_WhenNoApplicationsFound_ShouldReturnEmptyList()
    {
        // Arrange
        var fakeRepo = new FakeApplicationRepository();
        var currentUser = new FakeCurrentUser(true, "non_existent_seeker");
        var handler = new GetMyApplicationsHandler(fakeRepo, currentUser);
        var query = new GetMyApplicationsQuery(1, 20);

        // Act
        var result = await handler.HandleAsync(query, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
    }

    [Fact]
    public async Task HandleAsync_WhenJobOrTimeSlotIsNull_ShouldReturnSafeDefaultsWithoutThrowing()
    {
        // Arrange
        const string seekerId = "seeker_null_case";
        var fakeRepo = new FakeApplicationRepository();

        var app = new ApplicationEntity
        {
            Id = 5,
            JobSeekerId = seekerId,
            JobId = 0,
            JobTimeSlotId = 0,
            JobTimeSlot = null!,
            AppliedAtUtc = DateTime.UtcNow
        };

        fakeRepo.Applications.Add(app);

        var currentUser = new FakeCurrentUser(true, seekerId);
        var handler = new GetMyApplicationsHandler(fakeRepo, currentUser);
        var query = new GetMyApplicationsQuery(1, 20);

        // Act
        var result = await handler.HandleAsync(query, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);

        var dto = result.Value.Items.First();
        Assert.Equal(5, dto.Id);
        Assert.Equal(0, dto.JobId);
        Assert.Equal(string.Empty, dto.JobTitle);
        Assert.Equal(string.Empty, dto.RecruiterName);
        Assert.Equal(DateOnly.MinValue, dto.WorkDate);
        Assert.Equal(TimeSpan.Zero, dto.StartTime);
        Assert.Equal(TimeSpan.Zero, dto.EndTime);
        Assert.Null(dto.Salary);
    }

    [Fact]
    public async Task RecurringHistoryUsesGroupHoursWithoutInventingASpecificShift()
    {
        var repository = new FakeApplicationRepository();
        var group = new JobRecurringShift { Id = 20, StartDate = new(2026, 11, 16), EndDate = new(2026, 12, 16),
            DaysOfWeek = "[1,3,5]", StartTime = TimeSpan.FromHours(22), EndTime = TimeSpan.FromHours(2) };
        repository.Applications.Add(new ApplicationEntity { Id = 1, JobSeekerId = "owner", JobId = 10,
            Job = new Job { Id = 10, JobType = JobType.RecurringParttime }, JobRecurringShiftId = 20, JobRecurringShift = group });
        var page = (await new GetMyApplicationsHandler(repository, new FakeCurrentUser(true, "owner"))
            .HandleAsync(new(1, 20))).Value;
        var item = Assert.Single(page.Items);
        Assert.Null(item.JobTimeSlotId);
        Assert.Equal(20, item.JobRecurringShiftId);
        Assert.Equal(group.StartTime, item.StartTime);
        Assert.Equal(group.EndTime, item.EndTime);
        Assert.Equal(JobType.RecurringParttime, item.JobType);
    }

    private sealed class FakeCurrentUser(bool isAuthenticated, string? userId) : ICurrentUser
    {
        public bool IsAuthenticated => isAuthenticated;
        public string? UserId => userId;
        public string? Email => null;
        public string? Role => "JobSeeker";
    }

    private sealed class FakeApplicationRepository : IApplicationRepository
    {
        public List<ApplicationEntity> Applications { get; } = new();

        public Task<(IReadOnlyList<ApplicationEntity> Items, int TotalCount)> GetMyApplicationsPagedAsync(
            string seekerId, ApplicationStatus? status, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
            => GetMyApplicationsPagedAsync(seekerId, status, pageNumber, pageSize, null, cancellationToken);

        public Task<(IReadOnlyList<ApplicationEntity> Items, int TotalCount)> GetMyApplicationsPagedAsync(
            string seekerId, ApplicationStatus? status, int pageNumber, int pageSize, long? jobId, CancellationToken cancellationToken = default)
        {
            var query = Applications.Where(a => a.JobSeekerId == seekerId);
            if (jobId.HasValue) query = query.Where(a => a.JobId == jobId.Value || a.JobId == 0 && a.JobTimeSlot?.JobId == jobId.Value);
            if (status.HasValue) query = query.Where(a => a.Status == status.Value);
            var list = query.ToList();
            var paged = list.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
            return Task.FromResult<(IReadOnlyList<ApplicationEntity> Items, int TotalCount)>((paged, list.Count));
        }

        public Task<ApplicationEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Applications.FirstOrDefault(a => a.Id == id));
        }

        public Task<IReadOnlyList<ApplicationEntity>> GetBySeekerIdAsync(string seekerId, CancellationToken cancellationToken = default)
        {
            var items = Applications.Where(a => a.JobSeekerId == seekerId).ToList();
            return Task.FromResult<IReadOnlyList<ApplicationEntity>>(items);
        }

        public Task<IReadOnlyList<ApplicationEntity>> GetByTimeSlotIdAsync(long timeSlotId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<ApplicationEntity>>(Array.Empty<ApplicationEntity>());
        }

        public Task AddAsync(ApplicationEntity application, CancellationToken cancellationToken = default)
        {
            Applications.Add(application);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(ApplicationEntity application, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public Task<bool> HasAlreadyAppliedAsync(string seekerId, long timeSlotId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(false);
        }

        public Task<(IReadOnlyList<ApplicationEntity> Items, int TotalCount)> GetJobCandidatesPagedAsync(
            long jobId, long? jobTimeSlotId, ApplicationStatus? status, string? keyword,
            IReadOnlyCollection<long>? matchedCriterionIds, bool matchAllCriteria,
            AiScreeningTaskStatus? aiScreeningStatus, int pageNumber, int pageSize,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<(IReadOnlyList<ApplicationEntity>, int)>((Array.Empty<ApplicationEntity>(), 0));
        }

        public Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(
            IReadOnlyCollection<string> jobSeekerIds, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyDictionary<string, (double?, int, int, int)>>(
                new Dictionary<string, (double?, int, int, int)>());
        }

        public Task<ApplicationEntity?> GetCandidateApplicationDetailAsync(
            long jobId, long applicationId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<ApplicationEntity?>(null);
        }
    }
}
