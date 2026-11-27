using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Application.Features.Reviews.Commands.ToggleReviewVisibility;
using CampusJob.Application.Features.Reviews.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public sealed class ToggleReviewVisibilityHandlerTests
{
    [Fact]
    public async Task HideReview_WithValidReason_PersistsModerationActionAndSystemAudit()
    {
        var review = CreateReview(id: 42, isHidden: false);
        var repo = new FakeReviewRepo(review);
        var moderation = new FakeModerationRepo();
        var uow = new FakeUow();
        var audit = new FakeSystemAudit();

        var handler = new ToggleReviewVisibilityHandler(repo, moderation, uow, audit);
        var result = await handler.HandleAsync(
            new ToggleReviewVisibilityCommand(42, IsHidden: true, Reason: "  Ngôn từ xúc phạm ứng viên  "),
            moderatorId: "mgr-1",
            canModerate: true);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsHidden);
        Assert.True(review.IsHidden);
        Assert.Equal(1, uow.SaveCalls);

        var action = Assert.Single(moderation.CreatedActions);
        Assert.Equal("mgr-1", action.ModeratorId);
        Assert.Equal(ModerationActionContentType.Review, action.ContentType);
        Assert.Equal("42", action.TargetId);
        Assert.Equal(ModerationActionAction.Hide, action.Action);
        Assert.Equal("VISIBLE", action.PreviousStatus);
        Assert.Equal("HIDDEN", action.NewStatus);
        Assert.Equal("Ngôn từ xúc phạm ứng viên", action.Reason);

        var log = Assert.Single(audit.Logs);
        Assert.Equal("REVIEW_VISIBILITY_CHANGED", log.EventType);
        Assert.Equal("mgr-1", log.ActorUserId);
        Assert.Equal(SystemLogCategory.DataChange, log.Category);
        var parsedDetails = System.Text.Json.Nodes.JsonNode.Parse(log.DetailsJson!);
        Assert.Equal("Ngôn từ xúc phạm ứng viên", parsedDetails?["reason"]?.GetValue<string>());
        Assert.Equal("Ngôn từ xúc phạm ứng viên", parsedDetails?["data"]?["reason"]?.GetValue<string>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    [InlineData("1234")]
    public async Task HideReview_WithMissingOrShortReason_ThrowsValidationWithoutSideEffects(string? reason)
    {
        var review = CreateReview(id: 42, isHidden: false);
        var repo = new FakeReviewRepo(review);
        var moderation = new FakeModerationRepo();
        var uow = new FakeUow();
        var audit = new FakeSystemAudit();

        var handler = new ToggleReviewVisibilityHandler(repo, moderation, uow, audit);

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(
            new ToggleReviewVisibilityCommand(42, IsHidden: true, Reason: reason),
            moderatorId: "mgr-1",
            canModerate: true));

        Assert.Equal(ErrorCode.ReviewModerationReasonRequired.Code, ex.ErrorCode.Code);
        Assert.False(review.IsHidden);
        Assert.Empty(moderation.CreatedActions);
        Assert.Equal(0, uow.SaveCalls);
        Assert.Empty(audit.Logs);
    }

    [Fact]
    public async Task HideReview_WithReasonOver500Chars_ThrowsValidation()
    {
        var review = CreateReview(id: 42, isHidden: false);
        var handler = new ToggleReviewVisibilityHandler(new FakeReviewRepo(review), new FakeModerationRepo(), new FakeUow(), new FakeSystemAudit());

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(
            new ToggleReviewVisibilityCommand(42, IsHidden: true, Reason: new string('a', 501)),
            moderatorId: "mgr-1",
            canModerate: true));

        Assert.Equal(ErrorCode.ReviewModerationReasonRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task ShowReview_WithoutReason_RestoresVisibilityAndRecordsAudit()
    {
        var review = CreateReview(id: 42, isHidden: true);
        var repo = new FakeReviewRepo(review);
        var moderation = new FakeModerationRepo();
        var uow = new FakeUow();
        var audit = new FakeSystemAudit();

        var handler = new ToggleReviewVisibilityHandler(repo, moderation, uow, audit);
        var result = await handler.HandleAsync(
            new ToggleReviewVisibilityCommand(42, IsHidden: false, Reason: null),
            moderatorId: "mgr-1",
            canModerate: true);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.IsHidden);
        Assert.False(review.IsHidden);
        Assert.Equal(1, uow.SaveCalls);

        var action = Assert.Single(moderation.CreatedActions);
        Assert.Equal(ModerationActionAction.Show, action.Action);
        Assert.Equal("HIDDEN", action.PreviousStatus);
        Assert.Equal("VISIBLE", action.NewStatus);
        Assert.Null(action.Reason);

        var log = Assert.Single(audit.Logs);
        Assert.Equal("REVIEW_VISIBILITY_CHANGED", log.EventType);
    }

    [Fact]
    public async Task ShowReview_WithReasonOver500Chars_ThrowsValidation()
    {
        var review = CreateReview(id: 42, isHidden: true);
        var handler = new ToggleReviewVisibilityHandler(new FakeReviewRepo(review), new FakeModerationRepo(), new FakeUow(), new FakeSystemAudit());

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(
            new ToggleReviewVisibilityCommand(42, IsHidden: false, Reason: new string('b', 501)),
            moderatorId: "mgr-1",
            canModerate: true));

        Assert.Equal(ErrorCode.ReviewModerationReasonTooLong.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task ToggleVisibility_WhenStateAlreadyMatches_SkipsDuplicateModerationAndAudit()
    {
        var review = CreateReview(id: 42, isHidden: true);
        var repo = new FakeReviewRepo(review);
        var moderation = new FakeModerationRepo();
        var uow = new FakeUow();
        var audit = new FakeSystemAudit();

        var handler = new ToggleReviewVisibilityHandler(repo, moderation, uow, audit);
        var result = await handler.HandleAsync(
            new ToggleReviewVisibilityCommand(42, IsHidden: true, Reason: "Lý do hợp lệ trên 5 ký tự"),
            moderatorId: "mgr-1",
            canModerate: true);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsHidden);
        Assert.Empty(moderation.CreatedActions);
        Assert.Equal(0, uow.SaveCalls);
        Assert.Empty(audit.Logs);
    }

    [Fact]
    public async Task ToggleVisibility_WhenReviewNotFound_ThrowsNotFound()
    {
        var handler = new ToggleReviewVisibilityHandler(new FakeReviewRepo(null), new FakeModerationRepo(), new FakeUow(), new FakeSystemAudit());

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(
            new ToggleReviewVisibilityCommand(999, IsHidden: true, Reason: "Lý do hợp lệ"),
            moderatorId: "mgr-1",
            canModerate: true));

        Assert.Equal(ErrorCode.ReviewNotFound.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task ToggleVisibility_WhenUnauthorizedRole_ThrowsForbidden()
    {
        var review = CreateReview(id: 42, isHidden: false);
        var handler = new ToggleReviewVisibilityHandler(new FakeReviewRepo(review), new FakeModerationRepo(), new FakeUow(), new FakeSystemAudit());

        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(
            new ToggleReviewVisibilityCommand(42, IsHidden: true, Reason: "Lý do hợp lệ"),
            moderatorId: "seeker-1",
            canModerate: false));

        Assert.Equal(ErrorCode.ReviewForbidden.Code, ex.ErrorCode.Code);
    }

    private static Review CreateReview(long id, bool isHidden) => new()
    {
        Id = id,
        ApplicationId = 100,
        RecruiterId = "rec-1",
        JobSeekerId = "js-1",
        Rating = 1,
        Comment = "Nội dung kiểm thử",
        IsHidden = isHidden,
        CreatedAtUtc = DateTime.UtcNow,
        Application = new Domain.Entities.Application
        {
            Id = 100,
            JobId = 55,
            Job = new Job { Id = 55, Title = "Phục vụ quán cà phê" }
        }
    };

    private sealed class FakeReviewRepo(Review? review) : IReviewRepository
    {
        public Task<IReadOnlyList<ReviewDto>> GetReviewsAsync(long? afterId, int take, int? rating, bool? isHidden, string? recruiterId, string? jobSeekerId, long? jobId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ReviewDto>>(Array.Empty<ReviewDto>());

        public Task<Review?> GetByIdAsync(long reviewId, CancellationToken cancellationToken = default)
            => Task.FromResult(review is not null && review.Id == reviewId ? review : null);

        public Task<ReviewDto?> GetReviewDtoByIdAsync(long reviewId, CancellationToken cancellationToken = default)
        {
            if (review is null || review.Id != reviewId) return Task.FromResult<ReviewDto?>(null);
            return Task.FromResult<ReviewDto?>(new ReviewDto
            {
                Id = review.Id,
                ApplicationId = review.ApplicationId,
                JobId = review.Application?.JobId ?? 0,
                JobTitle = review.Application?.Job?.Title ?? string.Empty,
                RecruiterId = review.RecruiterId,
                JobSeekerId = review.JobSeekerId,
                Rating = review.Rating,
                Comment = review.Comment,
                IsHidden = review.IsHidden,
                CreatedAtUtc = review.CreatedAtUtc
            });
        }
    }

    private sealed class FakeModerationRepo : IModerationRepository
    {
        public List<ModerationAction> CreatedActions { get; } = [];
        public Task<IReadOnlyList<ModerationDto>> GetPendingJobsAsync(long? afterId, int take, ModerationJobFilters filters, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<ModerationDto>> GetHistoryJobsAsync(long? afterId, int take, ModerationJobFilters filters, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task CreateModerationActionAsync(ModerationAction moderation, CancellationToken cancellationToken = default)
        {
            moderation.Id = CreatedActions.Count + 1;
            CreatedActions.Add(moderation);
            return Task.CompletedTask;
        }
        public Task<Job?> GetJobForModerationAsync(long id, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Post?> GetPostForModerationAsync(long id, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<PostComment?> GetCommentForModerationAsync(long id, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Review?> GetReviewForModerationAsync(long id, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<User?> GetUserForModerationAsync(string id, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<Domain.Entities.Application?> GetApplicationForModerationAsync(long id, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }

    private sealed class FakeUow : IUnitOfWork
    {
        public int SaveCalls { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCalls++;
            return Task.FromResult(1);
        }
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeSystemAudit : ISystemAudit
    {
        public List<SystemLog> Logs { get; } = [];
        public Task WriteAsync(SystemLog log, CancellationToken cancellationToken = default)
        {
            Logs.Add(log);
            return Task.CompletedTask;
        }
    }
}
