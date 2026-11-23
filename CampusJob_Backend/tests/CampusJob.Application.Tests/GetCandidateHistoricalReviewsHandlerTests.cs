using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Reviews.DTOs;
using CampusJob.Application.Features.Reviews.Queries.GetCandidateHistoricalReviews;
using CampusJob.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public class GetCandidateHistoricalReviewsHandlerTests
{
    private readonly FakeCurrentUser _currentUser = new();
    private readonly FakeJobRepository _jobRepo = new();
    private readonly FakeApplicationRepository _appRepo = new();
    private readonly FakeReviewRepository _reviewRepo = new();

    private GetCandidateHistoricalReviewsHandler CreateHandler()
    {
        return new GetCandidateHistoricalReviewsHandler(_currentUser, _jobRepo, _appRepo, _reviewRepo);
    }

    [Fact]
    public async Task HandleAsync_WhenUserNotAuthenticated_ThrowsAuthenticationRequired()
    {
        _currentUser.IsAuthenticated = false;
        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetCandidateHistoricalReviewsQuery(100, 1)));

        Assert.Equal(ErrorCode.AuthenticationRequired, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_WhenJobNotFound_ThrowsJobNotFound()
    {
        _currentUser.IsAuthenticated = true;
        _currentUser.UserId = "recruiter_1";
        _jobRepo.JobToReturn = null;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetCandidateHistoricalReviewsQuery(100, 1)));

        Assert.Equal(ErrorCode.JobNotFound, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_WhenJobNotOwnedByCurrentUser_ThrowsJobForbidden()
    {
        _currentUser.IsAuthenticated = true;
        _currentUser.UserId = "recruiter_1";
        _jobRepo.JobToReturn = new Job { Id = 100, RecruiterId = "other_recruiter", Title = "Job Title" };

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetCandidateHistoricalReviewsQuery(100, 1)));

        Assert.Equal(ErrorCode.JobForbidden, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_WhenApplicationNotFound_ThrowsApplicationNotFound()
    {
        _currentUser.IsAuthenticated = true;
        _currentUser.UserId = "recruiter_1";
        _jobRepo.JobToReturn = new Job { Id = 100, RecruiterId = "recruiter_1", Title = "Job Title" };
        _appRepo.CandidateDetailToReturn = null;

        var handler = CreateHandler();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetCandidateHistoricalReviewsQuery(100, 1)));

        Assert.Equal(ErrorCode.ApplicationNotFound, ex.ErrorCode);
    }

    [Fact]
    public async Task HandleAsync_WhenValid_ReturnsHistoricalReviewsWithCorrectAttributes()
    {
        // Arrange
        _currentUser.IsAuthenticated = true;
        _currentUser.UserId = "recruiter_1";
        _jobRepo.JobToReturn = new Job { Id = 100, RecruiterId = "recruiter_1", Title = "Barista" };

        var app = new ApplicationEntity
        {
            Id = 1,
            JobId = 100,
            JobSeekerId = "seeker_42"
        };
        _appRepo.CandidateDetailToReturn = app;

        _appRepo.ReputationStatsToReturn = new Dictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>
        {
            ["seeker_42"] = (4.8, 12, 10, 0)
        };

        _reviewRepo.ReviewsToReturn = new List<CandidateHistoricalReviewDto>
        {
            new()
            {
                ReviewId = 101,
                Rating = 5,
                Comment = "Làm việc rất chăm chỉ, thái độ tích cực.",
                CreatedAtUtc = DateTime.UtcNow.AddDays(-5),
                JobId = 20,
                JobTitle = "Phục vụ tiệc cưới",
                CompanyName = "White Palace",
                CompanyLogoUrl = "https://cdn.example.com/logo1.png",
                IsCompanyVerified = true,
                IsCurrentRecruiter = false
            },
            new()
            {
                ReviewId = 102,
                Rating = 4,
                Comment = "Đúng giờ, cần chú ý kiểm kê tiền cẩn thận hơn.",
                CreatedAtUtc = DateTime.UtcNow.AddDays(-20),
                JobId = 30,
                JobTitle = "Pha chế ca sáng",
                CompanyName = "The Coffee House",
                CompanyLogoUrl = "https://cdn.example.com/logo2.png",
                IsCompanyVerified = true,
                IsCurrentRecruiter = true
            }
        };

        var handler = CreateHandler();

        // Act
        var result = await handler.HandleAsync(new GetCandidateHistoricalReviewsQuery(100, 1));

        // Assert
        Assert.True(result.IsSuccess);
        var response = result.Value;
        Assert.NotNull(response);
        Assert.Equal(4.8, response.AverageRating);
        Assert.Equal(12, response.TotalReviewsCount);
        Assert.Equal(2, response.Reviews.Count);

        // First review (other recruiter)
        var rev1 = response.Reviews[0];
        Assert.Equal(101, rev1.ReviewId);
        Assert.Equal(5, rev1.Rating);
        Assert.Equal("Làm việc rất chăm chỉ, thái độ tích cực.", rev1.Comment);
        Assert.Equal("Phục vụ tiệc cưới", rev1.JobTitle);
        Assert.Equal("White Palace", rev1.CompanyName);
        Assert.Equal("https://cdn.example.com/logo1.png", rev1.CompanyLogoUrl);
        Assert.True(rev1.IsCompanyVerified);
        Assert.False(rev1.IsCurrentRecruiter);

        // Second review (current recruiter)
        var rev2 = response.Reviews[1];
        Assert.Equal(102, rev2.ReviewId);
        Assert.Equal(4, rev2.Rating);
        Assert.Equal("The Coffee House", rev2.CompanyName);
        Assert.True(rev2.IsCurrentRecruiter);
        Assert.Equal(1, response.PageNumber);
        Assert.Equal(20, response.PageSize);
        Assert.False(response.HasMore);
    }

    [Fact]
    public async Task HandleAsync_ShouldPaginateReviewsAndSetHasMoreCorrectly()
    {
        _currentUser.IsAuthenticated = true;
        _currentUser.UserId = "recruiter_1";
        _jobRepo.JobToReturn = new Job { Id = 100, RecruiterId = "recruiter_1", Title = "Barista" };
        _appRepo.CandidateDetailToReturn = new ApplicationEntity { Id = 1, JobId = 100, JobSeekerId = "seeker_42" };
        _reviewRepo.ReviewsToReturn = Enumerable.Range(1, 5).Select(i => new CandidateHistoricalReviewDto
        {
            ReviewId = 200 + i,
            Rating = 5,
            Comment = $"Review #{i}",
            CreatedAtUtc = DateTime.UtcNow.AddDays(-i),
            JobId = 10 + i,
            JobTitle = $"Job {i}",
            CompanyName = $"Company {i}"
        }).ToList();

        var handler = CreateHandler();

        var page2 = await handler.HandleAsync(new GetCandidateHistoricalReviewsQuery(100, 1, pageNumber: 2, pageSize: 2));
        Assert.True(page2.IsSuccess);
        Assert.Equal(2, page2.Value.PageNumber);
        Assert.Equal(2, page2.Value.PageSize);
        Assert.True(page2.Value.HasMore);
        Assert.Equal(2, page2.Value.Reviews.Count);
        Assert.Equal(203, page2.Value.Reviews[0].ReviewId);
        Assert.Equal(2, _reviewRepo.CapturedSkip);
        Assert.Equal(3, _reviewRepo.CapturedTake);

        var page3 = await handler.HandleAsync(new GetCandidateHistoricalReviewsQuery(100, 1, pageNumber: 3, pageSize: 2));
        Assert.True(page3.IsSuccess);
        Assert.False(page3.Value.HasMore);
        Assert.Single(page3.Value.Reviews);
        Assert.Equal(205, page3.Value.Reviews[0].ReviewId);
    }

    [Fact]
    public async Task HandleAsync_ShouldNormalizeInvalidPageNumberAndClampPageSizeToFifty()
    {
        _currentUser.IsAuthenticated = true;
        _currentUser.UserId = "recruiter_1";
        _jobRepo.JobToReturn = new Job { Id = 100, RecruiterId = "recruiter_1", Title = "Barista" };
        _appRepo.CandidateDetailToReturn = new ApplicationEntity { Id = 1, JobId = 100, JobSeekerId = "seeker_42" };
        _reviewRepo.ReviewsToReturn = new List<CandidateHistoricalReviewDto>();

        var result = await CreateHandler().HandleAsync(new GetCandidateHistoricalReviewsQuery(100, 1, pageNumber: 0, pageSize: 999));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.PageNumber);
        Assert.Equal(50, result.Value.PageSize);
        Assert.Equal(0, _reviewRepo.CapturedSkip);
        Assert.Equal(51, _reviewRepo.CapturedTake);
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "recruiter_1";
        public string? Email { get; set; }
        public string? Role { get; set; } = "RECRUITER";
        public bool IsAuthenticated { get; set; } = true;
    }

    private sealed class FakeJobRepository : IJobRepository
    {
        public Job? JobToReturn { get; set; }

        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult(JobToReturn);
        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeApplicationRepository : IApplicationRepository
    {
        public ApplicationEntity? CandidateDetailToReturn { get; set; }
        public IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)> ReputationStatsToReturn { get; set; }
            = new Dictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>();

        public Task<ApplicationEntity?> GetCandidateApplicationDetailAsync(long jobId, long applicationId, CancellationToken cancellationToken = default)
        {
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
            Domain.Enums.ApplicationStatus? status,
            string? keyword,
            IReadOnlyCollection<long>? matchedCriterionIds,
            bool matchAllCriteria,
            Domain.Enums.AiScreeningTaskStatus? aiScreeningStatus,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<(IReadOnlyList<ApplicationEntity> Items, int TotalCount)>((new List<ApplicationEntity>(), 0));
        }
    }

    private sealed class FakeReviewRepository : IReviewRepository
    {
        public IReadOnlyList<CandidateHistoricalReviewDto> ReviewsToReturn { get; set; } = new List<CandidateHistoricalReviewDto>();
        public int CapturedSkip { get; private set; }
        public int? CapturedTake { get; private set; }

        public Task<IReadOnlyList<ReviewDto>> GetReviewsAsync(
            long? afterId,
            int take,
            int? rating,
            bool? isHidden,
            string? recruiterId,
            string? jobSeekerId,
            long? jobId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<ReviewDto>>(new List<ReviewDto>());
        }

        public Task<IReadOnlyList<CandidateHistoricalReviewDto>> GetCandidateHistoricalReviewsAsync(
            string jobSeekerId,
            string currentRecruiterId,
            int? take = null,
            CancellationToken cancellationToken = default)
        {
            return GetCandidateHistoricalReviewsAsync(jobSeekerId, currentRecruiterId, 0, take ?? int.MaxValue, cancellationToken);
        }

        public Task<IReadOnlyList<CandidateHistoricalReviewDto>> GetCandidateHistoricalReviewsAsync(
            string jobSeekerId,
            string currentRecruiterId,
            int skip,
            int take,
            CancellationToken cancellationToken = default)
        {
            CapturedSkip = skip;
            CapturedTake = take;
            var paged = ReviewsToReturn.Skip(skip).Take(take).ToList();
            return Task.FromResult<IReadOnlyList<CandidateHistoricalReviewDto>>(paged);
        }

        public Task<bool> ExistsByApplicationIdAsync(long applicationId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task AddAsync(Domain.Entities.Review review, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
