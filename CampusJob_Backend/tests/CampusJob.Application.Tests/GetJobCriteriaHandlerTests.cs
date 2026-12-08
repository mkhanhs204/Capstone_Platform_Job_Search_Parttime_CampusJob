using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Queries.GetJobCriteria;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class GetJobCriteriaHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobRepository _jobRepo = new();
    private readonly CandidateScoringSettingsRepositoryStub _scoringSettingsRepository = new();

    private GetJobCriteriaHandler CreateHandler()
    {
        return new GetJobCriteriaHandler(_currentUser, _jobRepo, _scoringSettingsRepository);
    }

    private static Job CreateSampleJob(string recruiterId = "recruiter_test_1", JobStatus status = JobStatus.Open)
    {
        return new Job
        {
            Id = 100,
            RecruiterId = recruiterId,
            Status = status,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
            CreatedAtUtc = DateTime.UtcNow.AddDays(-2),
            ExpiredAtUtc = DateTime.UtcNow.AddDays(10),
            JobCandidateCriteria = new List<JobCandidateCriterion>
            {
                new() { Id = 1, JobId = 100, CriterionName = "TOEIC", CriterionValue = ">= 650", IsRequired = true },
                new() { Id = 2, JobId = 100, CriterionName = "Kinh nghiệm", CriterionValue = ">= 1 năm", IsRequired = false }
            },
            Applications = new List<ApplicationEntity>()
        };
    }

    // =========================================================================
    // 1. AUTHENTICATION & AUTHORIZATION
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenUserIsNotAuthenticated()
    {
        _currentUser.IsAuthenticated = false;
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new GetJobCriteriaQuery(100)));
        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task HandleAsync_ShouldThrowValidationException_WhenJobIdIsNotPositive(long invalidJobId)
    {
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(new GetJobCriteriaQuery(invalidJobId)));
        Assert.True(ex.Errors.ContainsKey("JobId"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HandleAsync_ShouldThrowAppException_WhenUserIdIsNullOrWhitespace(string? invalidUserId)
    {
        _currentUser.UserId = invalidUserId;
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new GetJobCriteriaQuery(100)));
        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobNotFound()
    {
        _jobRepo.JobToReturn = null;
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new GetJobCriteriaQuery(999)));
        Assert.Equal(ErrorCode.JobNotFound, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenJobBelongsToDifferentRecruiter()
    {
        _currentUser.UserId = "recruiter_test_1";
        _jobRepo.JobToReturn = CreateSampleJob(recruiterId: "recruiter_other");
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new GetJobCriteriaQuery(100)));
        Assert.Equal(ErrorCode.JobForbidden, ex.ErrorCode);
    }

    // =========================================================================
    // 2. LOCK STATUS & LOCK REASON
    // =========================================================================

    [Theory]
    [InlineData(JobStatus.Closed)]
    [InlineData(JobStatus.Expired)]
    public async Task HandleAsync_ShouldSetIsLockedTrue_WithClosedOrExpiredReason_WhenJobIsClosedOrExpired(JobStatus uneditableStatus)
    {
        var job = CreateSampleJob(status: uneditableStatus);
        _jobRepo.JobToReturn = job;
        var handler = CreateHandler();

        var result = await handler.HandleAsync(new GetJobCriteriaQuery(100));

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsLocked);
        Assert.Contains("đã đóng hoặc đã hết hạn", result.Value.LockReason);
    }

    [Fact]
    public async Task HandleAsync_ShouldSetIsLockedTrue_WithApplicationsReason_WhenJobHasApplications()
    {
        var job = CreateSampleJob(status: JobStatus.Open);
        job.Applications.Add(new ApplicationEntity { Id = 10, JobId = 100 });
        _jobRepo.JobToReturn = job;
        var handler = CreateHandler();

        var result = await handler.HandleAsync(new GetJobCriteriaQuery(100));

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsLocked);
        Assert.Contains("đã có ứng viên nộp hồ sơ", result.Value.LockReason);
        Assert.Equal(1, result.Value.TotalApplicationsCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldSetIsLockedFalse_WithNullReason_WhenJobIsOpenAndHasNoApplications()
    {
        var job = CreateSampleJob(status: JobStatus.Open);
        _jobRepo.JobToReturn = job;
        var handler = CreateHandler();

        var result = await handler.HandleAsync(new GetJobCriteriaQuery(100));

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.IsLocked);
        Assert.Null(result.Value.LockReason);
        Assert.Equal(0, result.Value.TotalApplicationsCount);
    }

    // =========================================================================
    // 3. AI CRITERIA STATS CALCULATION
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldReturnCriteriaWithCorrectAggregatedStats_WhenApplicationsHaveCriteriaResults()
    {
        var job = CreateSampleJob(status: JobStatus.Open);

        // Application 1: Criterion 1 is Match, Criterion 2 is Unknown
        var app1 = new ApplicationEntity
        {
            Id = 1,
            JobId = 100,
            ApplicationCriteriaResults = new List<ApplicationCriteriaResult>
            {
                new() { CriterionId = 1, MatchStatus = CriteriaMatchStatus.Match },
                new() { CriterionId = 2, MatchStatus = CriteriaMatchStatus.Unknown }
            }
        };

        // Application 2: Criterion 1 is Match, Criterion 2 is NoMatch
        var app2 = new ApplicationEntity
        {
            Id = 2,
            JobId = 100,
            ApplicationCriteriaResults = new List<ApplicationCriteriaResult>
            {
                new() { CriterionId = 1, MatchStatus = CriteriaMatchStatus.Match },
                new() { CriterionId = 2, MatchStatus = CriteriaMatchStatus.NoMatch }
            }
        };

        // Application 3: Criterion 1 is NoMatch, Criterion 2 is Unknown
        var app3 = new ApplicationEntity
        {
            Id = 3,
            JobId = 100,
            ApplicationCriteriaResults = new List<ApplicationCriteriaResult>
            {
                new() { CriterionId = 1, MatchStatus = CriteriaMatchStatus.NoMatch },
                new() { CriterionId = 2, MatchStatus = CriteriaMatchStatus.Unknown }
            }
        };

        job.Applications.Add(app1);
        job.Applications.Add(app2);
        job.Applications.Add(app3);
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();

        var result = await handler.HandleAsync(new GetJobCriteriaQuery(100));

        Assert.True(result.IsSuccess);
        var criteria = result.Value.Criteria;
        Assert.Equal(2, criteria.Count);

        var c1 = criteria.First(c => c.Id == 1);
        Assert.Equal(2, c1.MatchedCount);
        Assert.Equal(1, c1.NoMatchCount);
        Assert.Equal(0, c1.UnknownCount);

        var c2 = criteria.First(c => c.Id == 2);
        Assert.Equal(0, c2.MatchedCount);
        Assert.Equal(1, c2.NoMatchCount);
        Assert.Equal(2, c2.UnknownCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldReturnZeroStats_WhenCriterionHasNoResultsYet()
    {
        var job = CreateSampleJob(status: JobStatus.Open);
        job.Applications.Add(new ApplicationEntity { Id = 1, JobId = 100 }); // Chưa có ApplicationCriteriaResults
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();

        var result = await handler.HandleAsync(new GetJobCriteriaQuery(100));

        Assert.True(result.IsSuccess);
        Assert.All(result.Value.Criteria, c =>
        {
            Assert.Equal(0, c.MatchedCount);
            Assert.Equal(0, c.NoMatchCount);
            Assert.Equal(0, c.UnknownCount);
        });
    }

    [Fact]
    public async Task HandleAsync_UsesCurrentThresholdForGeneralCriterionStats()
    {
        var job = CreateSampleJob();
        job.JobCandidateCriteria.Single(c => c.Id == 1).CriterionName = "Tiếng Anh";
        job.Applications.Add(new ApplicationEntity
        {
            Id = 1,
            JobId = job.Id,
            ApplicationCriteriaResults =
            [
                new() { CriterionId = 1, MatchStatus = CriteriaMatchStatus.NoMatch, MatchPercentage = 50m },
                new() { CriterionId = 2, MatchStatus = CriteriaMatchStatus.NoMatch, MatchPercentage = 50m }
            ]
        });
        _jobRepo.JobToReturn = job;
        _scoringSettingsRepository.Settings = new(GeneralCriterionPassThreshold: 10);

        var result = await CreateHandler().HandleAsync(new GetJobCriteriaQuery(100));

        var english = Assert.Single(result.Value.Criteria, c => c.Id == 1);
        Assert.Equal(1, english.NoMatchCount);
        var experience = Assert.Single(result.Value.Criteria, c => c.Id == 2);
        Assert.Equal(1, experience.MatchedCount);
        Assert.Equal(0, experience.NoMatchCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldReturnEmptyCriteria_WhenJobHasNoCriteria()
    {
        var job = CreateSampleJob(status: JobStatus.Open);
        job.JobCandidateCriteria.Clear();
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();

        var result = await handler.HandleAsync(new GetJobCriteriaQuery(100));

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Criteria);
    }

    [Fact]
    public async Task HandleAsync_ShouldMapAiAndManagerModerationStatusCorrectly()
    {
        var job = CreateSampleJob(status: JobStatus.Open);
        job.AiModerationStatus = JobAiModerationStatus.Flagged;
        job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
        _jobRepo.JobToReturn = job;

        var handler = CreateHandler();

        var result = await handler.HandleAsync(new GetJobCriteriaQuery(100));

        Assert.True(result.IsSuccess);
        Assert.Equal("FLAGGED", result.Value.AiModerationStatus);
        Assert.Equal("PENDING", result.Value.ManagerModerationStatus);
    }

    [Fact]
    public async Task HandleAsync_ShouldNotLockCriteria_WhenDraftJobHasPastExpiredAtUtc()
    {
        var job = CreateSampleJob(status: JobStatus.Draft);
        job.ExpiredAtUtc = DateTime.UtcNow.AddDays(-5);
        _jobRepo.JobToReturn = job;

        var result = await CreateHandler().HandleAsync(new GetJobCriteriaQuery(100));

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.IsLocked);
        Assert.Null(result.Value.LockReason);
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

        public Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default)
        {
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
}
