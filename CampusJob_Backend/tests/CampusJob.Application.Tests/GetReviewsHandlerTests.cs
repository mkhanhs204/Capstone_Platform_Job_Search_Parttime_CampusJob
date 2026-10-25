using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Reviews.DTOs;
using CampusJob.Application.Features.Reviews.Queries.GetReviews;

namespace CampusJob.Application.Tests;

public class GetReviewsHandlerTests
{
    [Fact]
    public async Task GetReviews_ReturnsVisibleHiddenAndRatingOnlyReviewsAcrossPages()
    {
        var store = new Store();
        store.Rows.AddRange([
            new() { Id = 10, Rating = 5, Comment = "Good work" },
            new() { Id = 9, Rating = 1, Comment = "Hidden review", IsHidden = true },
            new() { Id = 8, Rating = 4, Comment = null }
        ]);
        var handler = new GetReviewsHandler(store);

        var first = (await handler.HandleAsync(new() { Limit = 2 }, "manager", true)).Value;
        var next = (await handler.HandleAsync(
            new() { Limit = 2, AfterId = first.NextAfterId }, "manager", true)).Value;

        Assert.Equal(new long[] { 10, 9 }, first.Items.Select(review => review.Id));
        Assert.True(first.Items[1].IsHidden);
        Assert.True(first.HasMore);
        Assert.Equal(9L, first.NextAfterId);
        Assert.Equal(8L, Assert.Single(next.Items).Id);
        Assert.Null(next.Items[0].Comment);
        Assert.False(next.HasMore);
        Assert.Null(next.NextAfterId);
    }

    [Fact]
    public async Task GetReviews_EmptyListHasNoNextCursor()
    {
        var result = await new GetReviewsHandler(new Store()).HandleAsync(new(), "manager", true);

        Assert.Empty(result.Value.Items);
        Assert.False(result.Value.HasMore);
        Assert.Null(result.Value.NextAfterId);
    }

    [Fact]
    public async Task GetReviews_ExactlyFullPageHasNoNextCursor()
    {
        var store = new Store();
        store.Rows.AddRange([new() { Id = 2 }, new() { Id = 1 }]);

        var result = await new GetReviewsHandler(store).HandleAsync(new() { Limit = 2 }, "manager", true);

        Assert.Equal(2, result.Value.Items.Count);
        Assert.False(result.Value.HasMore);
        Assert.Null(result.Value.NextAfterId);
    }

    [Fact]
    public async Task GetReviews_PassesNormalizedFiltersAndCancellationToRepository()
    {
        var store = new Store();
        using var cancellation = new CancellationTokenSource();

        await new GetReviewsHandler(store).HandleAsync(new()
        {
            AfterId = 100, Limit = 50, Rating = 1, IsHidden = true,
            RecruiterId = " recruiter-1 ", JobSeekerId = " student-1 ", JobId = 42
        }, "manager", true, cancellation.Token);

        Assert.Equal((100L, 51, 1, true, "recruiter-1", "student-1", 42L), store.LastQuery);
        Assert.Equal(cancellation.Token, store.LastToken);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetReviews_RequiresAuthenticatedUserBeforeReadingData(string userId)
    {
        var store = new Store();

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new GetReviewsHandler(store).HandleAsync(new(), userId, true));

        Assert.Same(ErrorCode.AuthenticationRequired, exception.ErrorCode);
        Assert.Equal(0, store.Reads);
    }

    [Fact]
    public async Task GetReviews_RejectsNonManagerBeforeReadingData()
    {
        var store = new Store();

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new GetReviewsHandler(store).HandleAsync(new(), "other-user", false));

        Assert.Same(ErrorCode.ReviewForbidden, exception.ErrorCode);
        Assert.Equal(0, store.Reads);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(-1, null)]
    [InlineData(51, null)]
    [InlineData(10, 0L)]
    [InlineData(10, -1L)]
    public async Task GetReviews_RejectsInvalidPaginationBeforeReadingData(int limit, long? afterId)
    {
        var store = new Store();

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new GetReviewsHandler(store).HandleAsync(new() { Limit = limit, AfterId = afterId }, "manager", true));

        Assert.Same(ErrorCode.ReviewPaginationInvalid, exception.ErrorCode);
        Assert.Equal(0, store.Reads);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(256)]
    public async Task GetReviews_RejectsInvalidRatingBeforeReadingData(int rating)
    {
        var store = new Store();

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new GetReviewsHandler(store).HandleAsync(new() { Rating = rating }, "manager", true));

        Assert.Same(ErrorCode.ReviewRatingInvalid, exception.ErrorCode);
        Assert.Equal(0, store.Reads);
    }

    public static IEnumerable<object[]> InvalidFilters =>
    [
        [new GetReviewsQuery { JobId = 0 }],
        [new GetReviewsQuery { JobId = -1 }],
        [new GetReviewsQuery { RecruiterId = " " }],
        [new GetReviewsQuery { JobSeekerId = " " }],
        [new GetReviewsQuery { RecruiterId = new string('a', 51) }],
        [new GetReviewsQuery { JobSeekerId = new string('a', 51) }]
    ];

    [Theory]
    [MemberData(nameof(InvalidFilters))]
    public async Task GetReviews_RejectsInvalidFiltersBeforeReadingData(GetReviewsQuery query)
    {
        var store = new Store();

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new GetReviewsHandler(store).HandleAsync(query, "manager", true));

        Assert.Same(ErrorCode.ReviewFilterInvalid, exception.ErrorCode);
        Assert.Equal(0, store.Reads);
    }

    private sealed class Store : IReviewRepository
    {
        public List<ReviewDto> Rows { get; } = [];
        public int Reads { get; private set; }
        public (long? AfterId, int Take, int? Rating, bool? IsHidden, string? RecruiterId,
            string? JobSeekerId, long? JobId) LastQuery { get; private set; }
        public CancellationToken LastToken { get; private set; }

        public Task<IReadOnlyList<ReviewDto>> GetReviewsAsync(long? afterId, int take, int? rating,
            bool? isHidden, string? recruiterId, string? jobSeekerId, long? jobId,
            CancellationToken cancellationToken = default)
        {
            Reads++;
            LastQuery = (afterId, take, rating, isHidden, recruiterId, jobSeekerId, jobId);
            LastToken = cancellationToken;
            return Task.FromResult<IReadOnlyList<ReviewDto>>(Rows
                .Where(review => !afterId.HasValue || review.Id < afterId.Value)
                .OrderByDescending(review => review.Id).Take(take).ToList());
        }
    }
}
