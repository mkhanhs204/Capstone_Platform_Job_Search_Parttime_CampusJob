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

        var handler = new GetMyApplicationsHandler(fakeRepo);
        var query = new GetMyApplicationsQuery(seekerId);

        // Act
        var result = await handler.HandleAsync(query, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);

        var dto = result.Value[0];
        Assert.Equal(1, dto.Id);
        Assert.Equal(seekerId, dto.JobSeekerId);
        Assert.Equal(42, dto.JobId);
        Assert.Equal(101, dto.JobTimeSlotId);
        Assert.Equal("Nhân viên phục vụ part-time", dto.JobTitle);
        Assert.Equal("The Coffee House Cầu Giấy", dto.CompanyName);
        Assert.Equal(new DateOnly(2026, 11, 15), dto.WorkDate);
        Assert.Equal(new TimeSpan(8, 0, 0), dto.StartTime);
        Assert.Equal(new TimeSpan(12, 0, 0), dto.EndTime);
        Assert.Equal(30000m, dto.SalaryPerHour);
        Assert.Equal(ApplicationStatus.Offered, dto.Status);
        Assert.Equal(nowUtc, dto.CreatedAtUtc);
        Assert.Equal(expiresUtc, dto.OfferExpiresAtUtc);
    }

    [Fact]
    public async Task HandleAsync_WhenNoApplicationsFound_ShouldReturnEmptyList()
    {
        // Arrange
        var fakeRepo = new FakeApplicationRepository();
        var handler = new GetMyApplicationsHandler(fakeRepo);
        var query = new GetMyApplicationsQuery("non_existent_seeker");

        // Act
        var result = await handler.HandleAsync(query, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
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

        var handler = new GetMyApplicationsHandler(fakeRepo);
        var query = new GetMyApplicationsQuery(seekerId);

        // Act
        var result = await handler.HandleAsync(query, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);

        var dto = result.Value[0];
        Assert.Equal(5, dto.Id);
        Assert.Equal(0, dto.JobId);
        Assert.Equal(string.Empty, dto.JobTitle);
        Assert.Equal(string.Empty, dto.CompanyName);
        Assert.Equal(DateOnly.MinValue, dto.WorkDate);
        Assert.Equal(TimeSpan.Zero, dto.StartTime);
        Assert.Equal(TimeSpan.Zero, dto.EndTime);
        Assert.Equal(0m, dto.SalaryPerHour);
    }

    private sealed class FakeApplicationRepository : IApplicationRepository
    {
        public List<ApplicationEntity> Applications { get; } = new();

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
