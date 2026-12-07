using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Application.Features.Reviews.DTOs;
using CampusJob.Application.Features.Reviews.Queries.GetMyReviews;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Tests;

public sealed class GetMyReviewsHandlerTests
{
    [Fact]
    public async Task HandleAsync_ThrowsAuthenticationRequired_WhenUnauthenticated()
    {
        var handler = new GetMyReviewsHandler(
            new FakeUser { IsAuthenticated = false },
            new FakeReviewRepo(),
            new FakeAppRepo());

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new GetMyReviewsQuery()));
        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task HandleAsync_ReturnsSummaryAndFiltersByStatus()
    {
        var reviewRepo = new FakeReviewRepo
        {
            MyReviews =
            [
                new MyReviewItemDto { ReviewId = 3, Rating = 5, IsHidden = false, DisputeStatus = "NONE", CanReport = true },
                new MyReviewItemDto { ReviewId = 2, Rating = 1, IsHidden = false, DisputeStatus = "PENDING", CanReport = false },
                new MyReviewItemDto { ReviewId = 1, Rating = 2, IsHidden = true, DisputeStatus = "RESOLVED", CanReport = false }
            ]
        };
        var appRepo = new FakeAppRepo
        {
            Reputation = (4.8, 3, 12, 1)
        };

        var handler = new GetMyReviewsHandler(new FakeUser(), reviewRepo, appRepo);

        var allResult = await handler.HandleAsync(new GetMyReviewsQuery(1, 20, "ALL"));
        Assert.True(allResult.IsSuccess);
        Assert.Equal(4.8, allResult.Value.Summary.AverageRating);
        Assert.Equal(3, allResult.Value.Summary.TotalReviewsCount);
        Assert.True(allResult.Value.Summary.IsEligibleForAiScreening);
        Assert.Equal(12, allResult.Value.Summary.CompletedCountAllTime);
        Assert.Equal(1, allResult.Value.Summary.NoShowCountLast12Months);
        Assert.Equal(1, allResult.Value.Summary.VisibleCount);
        Assert.Equal(1, allResult.Value.Summary.DisputedCount);
        Assert.Equal(1, allResult.Value.Summary.HiddenCount);
        Assert.Equal(3, allResult.Value.Items.Count);

        var disputedOnly = await handler.HandleAsync(new GetMyReviewsQuery(1, 20, "DISPUTED"));
        Assert.Single(disputedOnly.Value.Items);
        Assert.Equal(2, disputedOnly.Value.Items[0].ReviewId);

        var hiddenOnly = await handler.HandleAsync(new GetMyReviewsQuery(1, 20, "HIDDEN"));
        Assert.Single(hiddenOnly.Value.Items);
        Assert.Equal(1, hiddenOnly.Value.Items[0].ReviewId);
    }

    [Fact]
    public void CandidateEvaluationInputBuilder_HidesAverageRatingWhenBelowThreeReviews_AndShowsWhenAtLeastThree()
    {
        var app = new ApplicationEntity
        {
            JobSeekerId = "seeker-1",
            JobSeeker = new JobSeeker
            {
                Id = "seeker-1",
                User = new User { Id = "seeker-1", FullName = "Nguyen Van A", Username = "nguyenvana" }
            }
        };

        var belowThreshold = CandidateEvaluationInputBuilder.BuildProfileTextSources(app, (2.0, 2, 10, 1));
        var belowText = belowThreshold.Single(s => s.SourceId == "profile:preferences-and-reputation").Text;
        Assert.DoesNotContain("2.0/5.0 sao", belowText);
        Assert.Contains("2/3 lượt đánh giá tối thiểu", belowText);
        Assert.Contains("12 tháng gần nhất: 1 lần", belowText);

        var meetsThreshold = CandidateEvaluationInputBuilder.BuildProfileTextSources(app, (4.7, 3, 10, 0));
        var meetsText = meetsThreshold.Single(s => s.SourceId == "profile:preferences-and-reputation").Text;
        Assert.Contains("4.7/5.0 sao (3 lượt đánh giá", meetsText);
    }

    private sealed class FakeUser : ICurrentUser
    {
        public string? UserId { get; set; } = "seeker-1";
        public string? Email => "seeker@example.com";
        public string? Role => "JOBSEEKER";
        public bool IsAuthenticated { get; set; } = true;
    }

    private sealed class FakeReviewRepo : IReviewRepository
    {
        public IReadOnlyList<MyReviewItemDto> MyReviews { get; set; } = Array.Empty<MyReviewItemDto>();

        public Task<IReadOnlyList<ReviewDto>> GetReviewsAsync(long? afterId, int take, int? rating, bool? isHidden, string? recruiterId, string? jobSeekerId, long? jobId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ReviewDto>>(Array.Empty<ReviewDto>());

        public Task<IReadOnlyList<MyReviewItemDto>> GetMyReviewsAsync(string jobSeekerId, CancellationToken cancellationToken = default)
            => Task.FromResult(MyReviews);
    }

    private sealed class FakeAppRepo : IApplicationRepository
    {
        public (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount) Reputation { get; set; } = (null, 0, 0, 0);

        public Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(IReadOnlyCollection<string> jobSeekerIds, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>>(
                jobSeekerIds.ToDictionary(id => id, _ => Reputation));

        public Task<ApplicationEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<ApplicationEntity>> GetBySeekerIdAsync(string seekerId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<ApplicationEntity>> GetByTimeSlotIdAsync(long timeSlotId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task AddAsync(ApplicationEntity application, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task UpdateAsync(ApplicationEntity application, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> HasAlreadyAppliedAsync(string seekerId, long timeSlotId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<ApplicationEntity?> GetCandidateApplicationDetailAsync(long jobId, long applicationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }
}
