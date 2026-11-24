using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Community.DTOs;
using CampusJob.Application.Features.Community.Queries.GetCommunityPosts;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Application.Features.Moderation.Queries.GetPendingJobs;
using CampusJob.Application.Features.Report.DTOs;
using CampusJob.Application.Features.Report.Queries.GetReports;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class ListFilteringHandlerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Community_PassesFiltersCursorAndVisibilityPermission(bool canManage)
    {
        var store = new Store();
        var query = new GetCommunityPostsQuery
        {
            AfterId = 42, Limit = 2, Search = " tips ", Type = PostType.Tip,
            AuthorId = "author", IsHidden = canManage ? true : false,
            FromDateUtc = new(2026, 10, 1), ToDateUtc = new(2026, 10, 20)
        };
        using var cancellation = new CancellationTokenSource();

        var result = await new GetCommunityPostsHandler(store).HandleAsync(query, canManage, cancellation.Token);

        Assert.Same(query, store.PostFilters);
        Assert.Equal(canManage, store.CanManage);
        Assert.Equal(42, store.AfterId);
        Assert.Equal(3, store.Take);
        Assert.Equal(cancellation.Token, store.Token);
        Assert.True(result.Value.HasMore);
        Assert.Equal(9L, result.Value.NextAfterId);
    }

    [Fact]
    public async Task Community_PublicCallerCannotRequestHiddenPosts()
    {
        var store = new Store();
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new GetCommunityPostsHandler(store).HandleAsync(new() { IsHidden = true }));

        Assert.Same(ErrorCode.CommunityHiddenPostsForbidden, exception.ErrorCode);
        Assert.Equal(0, store.Reads);
    }

    public static IEnumerable<object[]> InvalidCommunityFilters =>
    [
        [new GetCommunityPostsQuery { Type = (PostType)99 }],
        [new GetCommunityPostsQuery { AuthorId = " " }],
        [new GetCommunityPostsQuery { AuthorId = new string('a', 51) }],
        [new GetCommunityPostsQuery { Search = new string('a', 201) }],
        [new GetCommunityPostsQuery { FromDateUtc = new(2026, 10, 20), ToDateUtc = new(2026, 10, 1) }],
        [new GetCommunityPostsQuery { AfterId = 0 }]
    ];

    [Theory]
    [MemberData(nameof(InvalidCommunityFilters))]
    public async Task Community_RejectsInvalidFiltersBeforeReading(GetCommunityPostsQuery query)
    {
        var store = new Store();
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new GetCommunityPostsHandler(store).HandleAsync(query, true));

        Assert.Equal(ErrorType.Validation, exception.ErrorCode.Type);
        Assert.Equal(0, store.Reads);
    }

    [Theory]
    [InlineData(false, "requested-reporter")]
    [InlineData(true, "current-user")]
    public async Task Reports_PreservesFiltersAndNeverOverridesMineScope(bool mine, string expectedReporter)
    {
        var store = new Store();
        var query = new GetReportsQuery
        {
            AfterId = 42, Limit = 2, ReporterId = " requested-reporter ",
            TargetType = ReportTargetType.Post, TargetId = "10", Status = ReportStatus.Pending,
            Search = "spam", FromDateUtc = new(2026, 10, 1), ToDateUtc = new(2026, 10, 20)
        };
        using var cancellation = new CancellationTokenSource();

        var result = await new GetReportsHandler(store, new()).HandleAsync(
            query, "current-user", canManage: !mine, mine: mine, cancellationToken: cancellation.Token);

        Assert.Same(query, store.ReportFilters);
        Assert.Equal(expectedReporter, store.ReporterId);
        Assert.Equal(42, store.AfterId);
        Assert.Equal(3, store.Take);
        Assert.Equal(cancellation.Token, store.Token);
        Assert.Empty(result.Value.Items);
        Assert.False(result.Value.HasMore);
        Assert.Null(result.Value.NextAfterId);
    }

    public static IEnumerable<object[]> InvalidReportFilters =>
    [
        [new GetReportsQuery { TargetType = (ReportTargetType)99 }],
        [new GetReportsQuery { ReporterId = " " }],
        [new GetReportsQuery { TargetId = " " }],
        [new GetReportsQuery { ReporterId = new string('a', 51) }],
        [new GetReportsQuery { TargetId = new string('a', 51) }],
        [new GetReportsQuery { Search = new string('a', 201) }],
        [new GetReportsQuery { FromDateUtc = new(2026, 10, 20), ToDateUtc = new(2026, 10, 1) }]
    ];

    [Theory]
    [MemberData(nameof(InvalidReportFilters))]
    public async Task Reports_RejectsInvalidFiltersBeforeReading(GetReportsQuery query)
    {
        var store = new Store();
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new GetReportsHandler(store, new()).HandleAsync(query, "manager", true));

        Assert.Equal(ErrorType.Validation, exception.ErrorCode.Type);
        Assert.Equal(0, store.Reads);
    }

    [Fact]
    public async Task PendingJobs_PassesAllFiltersAndPagination()
    {
        var store = new Store();
        var query = new GetModerationJobsQuery
        {
            AfterId = 42, Limit = 2, Search = "barista", RecruiterId = "recruiter",
            CategoryId = 3, Status = JobStatus.Draft, AiModerationStatus = JobAiModerationStatus.Flagged,
            IsHidden = false, Urgent = true, FromDateUtc = new(2026, 10, 1), ToDateUtc = new(2026, 10, 20)
        };
        using var cancellation = new CancellationTokenSource();

        var result = await new GetPendingJobsHandler(store).HandleAsync(query, "manager", true, cancellation.Token);

        Assert.Same(query, store.JobFilters);
        Assert.Equal(42, store.AfterId);
        Assert.Equal(3, store.Take);
        Assert.Equal(cancellation.Token, store.Token);
        Assert.Empty(result.Value.Items);
        Assert.False(result.Value.HasMore);
    }

    public static IEnumerable<object[]> InvalidJobFilters =>
    [
        [new GetModerationJobsQuery { RecruiterId = " " }],
        [new GetModerationJobsQuery { RecruiterId = new string('a', 51) }],
        [new GetModerationJobsQuery { CategoryId = 0 }],
        [new GetModerationJobsQuery { CategoryId = -1 }],
        [new GetModerationJobsQuery { Status = (JobStatus)99 }],
        [new GetModerationJobsQuery { AiModerationStatus = (JobAiModerationStatus)99 }],
        [new GetModerationJobsQuery { Search = new string('a', 201) }],
        [new GetModerationJobsQuery { FromDateUtc = new(2026, 10, 20), ToDateUtc = new(2026, 10, 1) }]
    ];

    [Theory]
    [MemberData(nameof(InvalidJobFilters))]
    public async Task PendingJobs_RejectsInvalidFiltersBeforeReading(GetModerationJobsQuery query)
    {
        var store = new Store();
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            new GetPendingJobsHandler(store).HandleAsync(query, "manager", true));

        Assert.Same(ErrorCode.ModerationFilterInvalid, exception.ErrorCode);
        Assert.Equal(0, store.Reads);
    }

    private sealed class Store : IPostRepository, IReportRepository, IModerationRepository
    {
        public Task<PostItemDto?> GetPostDetailAsync(long id, bool canManage, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public CommunityPostFilters? PostFilters { get; private set; }
        public ReportFilters? ReportFilters { get; private set; }
        public ModerationJobFilters? JobFilters { get; private set; }
        public string? ReporterId { get; private set; }
        public bool CanManage { get; private set; }
        public int Reads { get; private set; }
        public long? AfterId { get; private set; }
        public int Take { get; private set; }
        public CancellationToken Token { get; private set; }

        private void Record(long? afterId, int take, CancellationToken token)
        {
            Reads++;
            AfterId = afterId;
            Take = take;
            Token = token;
        }

        public Task<IReadOnlyList<PostItemDto>> GetCommunityPostsAsync(long? afterId, int take,
            CommunityPostFilters filters, bool canManage, CancellationToken cancellationToken = default)
        {
            Record(afterId, take, cancellationToken);
            PostFilters = filters;
            CanManage = canManage;
            return Task.FromResult<IReadOnlyList<PostItemDto>>([new() { Id = 10 }, new() { Id = 9 }, new() { Id = 8 }]);
        }

        public Task<IReadOnlyList<ReportDto>> GetReportsAsync(long? afterId, int take,
            ReportFilters filters, string? reporterId, CancellationToken cancellationToken = default)
        {
            Record(afterId, take, cancellationToken);
            ReportFilters = filters;
            ReporterId = reporterId;
            return Task.FromResult<IReadOnlyList<ReportDto>>([]);
        }

        public Task<IReadOnlyList<ModerationDto>> GetPendingJobsAsync(long? afterId, int take,
            ModerationJobFilters filters, CancellationToken cancellationToken = default)
        {
            Record(afterId, take, cancellationToken);
            JobFilters = filters;
            return Task.FromResult<IReadOnlyList<ModerationDto>>([]);
        }

        public Task<IReadOnlyList<ModerationDto>> GetHistoryJobsAsync(long? afterId, int take,
            ModerationJobFilters filters, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        Task<Post?> IPostRepository.GetByIdAsync(long id, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<CampusJob.Domain.Entities.Report?> IReportRepository.GetByIdAsync(long id, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<IReadOnlyList<string>> IReportRepository.NotifyManagersNewReportAsync(CampusJob.Domain.Entities.Report report, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
        Task<IReadOnlyList<string>> IReportRepository.NotifyReportResolvedAsync(CampusJob.Domain.Entities.Report report, CampusJob.Domain.Enums.ReportStatus newStatus, string? managerId, string? managerNote, string? actionNote, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
        public Task AddAsync(Post post, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void DeletePost(Post post) => throw new NotSupportedException();
        public Task<PostLike?> GetLikeAsync(long postId, string currentUserId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddLikeAsync(PostLike postlike, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task EnsureLikeAsync(long postId, string userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void RemoveLike(PostLike postLike) => throw new NotSupportedException();
        public Task AddCommentAsync(PostComment comment, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PostComment?> GetCommentAsync(long postId, long commentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PostCommentDto>> GetPostCommentsAsync(long postId, long? afterId, int take, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task CreateReportAsync(CampusJob.Domain.Entities.Report report, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> TargetExistsAsync(ReportTargetType targetType, string targetId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> IsTargetOwnedByUserAsync(ReportTargetType targetType, string targetId, string userId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task EnrichTargetTitlesAsync(IReadOnlyList<ReportDto> items, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CreateModerationActionAsync(ModerationAction moderation, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Job?> GetJobForModerationAsync(long id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Post?> GetPostForModerationAsync(long id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PostComment?> GetCommentForModerationAsync(long id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Review?> GetReviewForModerationAsync(long id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<User?> GetUserForModerationAsync(string id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<CampusJob.Domain.Entities.Application?> GetApplicationForModerationAsync(long id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
