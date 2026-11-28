using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.Community.Commands.CreatePost;
using CampusJob.Application.Features.Community.Commands.UpdatePost;
using CampusJob.Application.Features.Community.DTOs;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeCommunityPost;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Application.Features.Community.Validation;
using System.Net;
using System.Text.Json;

namespace CampusJob.Application.Tests;

public class PostHandlerTests
{
    public static IEnumerable<object?[]> InvalidPosts()
    {
        foreach (var update in new[] { false, true })
        {
            yield return new object?[] { update, null, PostType.Experience, ErrorCode.CommunityContentRequired.Code };
            yield return new object?[] { update, "", PostType.Experience, ErrorCode.CommunityContentRequired.Code };
            yield return new object?[] { update, " \t\n", PostType.Experience, ErrorCode.CommunityContentRequired.Code };
            yield return new object?[] { update, new string('a', PostInputRules.MaxContentLength + 1), PostType.Experience, ErrorCode.CommunityContentTooLong.Code };
            yield return new object?[] { update, "Content", null, ErrorCode.CommunityPostTypeRequired.Code };
            yield return new object?[] { update, "Content", (PostType)(-1), ErrorCode.CommunityPostTypeInvalid.Code };
            yield return new object?[] { update, "Content", (PostType)3, ErrorCode.CommunityPostTypeInvalid.Code };
        }
    }

    [Theory]
    [MemberData(nameof(InvalidPosts))]
    public async Task CreateAndUpdate_RejectInvalidInputBeforeAccessingStore(
        bool update, string? content, PostType? type, int expectedErrorCode)
    {
        var store = new Store();

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            HandleAsync(store, update, content, type));

        Assert.Equal(expectedErrorCode, exception.ErrorCode.Code);
        Assert.Equal(0, store.Reads);
        Assert.Equal(0, store.Adds);
        Assert.Equal(0, store.Saves);
        Assert.Equal("Original", store.Post!.Content);
        Assert.Equal(PostType.Experience, store.Post.Type);
        Assert.Equal(0, store.AiClient.Calls);
    }

    [Theory]
    [InlineData(false, PostType.Experience)]
    [InlineData(false, PostType.Tip)]
    [InlineData(false, PostType.Warning)]
    [InlineData(true, PostType.Experience)]
    [InlineData(true, PostType.Tip)]
    [InlineData(true, PostType.Warning)]
    public async Task CreateAndUpdate_AcceptLengthBoundaryAndPreserveContent(bool update, PostType type)
    {
        var store = new Store();
        var content = " " + new string('a', 1000 - 2) + " ";

        await HandleAsync(store, update, content, type);

        Assert.Equal(content, store.Post!.Content);
        Assert.Equal(type, store.Post.Type);
        Assert.Equal("author", store.Post.UserId);
        Assert.Equal(update ? 0 : 1, store.Adds);
        Assert.Equal(1, store.Saves);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateAndUpdate_RequireAuthenticationBeforeValidation(bool update)
    {
        var store = new Store();

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            HandleAsync(store, update, null, null, ""));

        Assert.Same(ErrorCode.AuthenticationRequired, exception.ErrorCode);
        Assert.Equal(0, store.Reads);
        Assert.Equal(0, store.Adds);
        Assert.Equal(0, store.Saves);
        Assert.Equal(0, store.AiClient.Calls);
    }

    [Fact]
    public async Task Update_RejectsOtherAuthorsWithoutChangingPost()
    {
        var store = new Store();

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            HandleAsync(store, true, "Updated", PostType.Tip, "other"));

        Assert.Same(ErrorCode.PostForbidden, exception.ErrorCode);
        Assert.Equal(0, store.AiClient.Calls);
        Assert.Equal("Original", store.Post!.Content);
        Assert.Equal(PostType.Experience, store.Post.Type);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task Update_RejectsMissingPost()
    {
        var store = new Store { Post = null };

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            HandleAsync(store, true, "Updated", PostType.Tip));

        Assert.Same(ErrorCode.CommunityPostNotFound, exception.ErrorCode);
        Assert.Equal(0, store.Saves);
        Assert.Equal(0, store.AiClient.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateAndUpdate_SaveFlaggedContentForReviewWithoutPublishing(bool update)
    {
        var store = new Store();
        store.AiClient.Response = new(
            AiAnalysisStatus.Success,
            new[] { new AiFinding("SPAM", 95m, "Repeated advertisement") },
            "Spam detected.");

        await HandleAsync(store, update, "Repeated advertisement", PostType.Tip);

        Assert.Equal(update ? 0 : 1, store.Adds);
        Assert.Equal(1, store.Saves);
        Assert.True(store.Post!.IsHidden);
        Assert.Equal(PostModerationStatus.PendingReview, store.Post.ModerationStatus);
        Assert.Equal(95m, store.Post.AiConfidenceScore);
        Assert.Equal(1, store.AiClient.Calls);
    }

    [Theory]
    [InlineData(false, AiAnalysisStatus.Blocked)]
    [InlineData(false, AiAnalysisStatus.Failed)]
    [InlineData(true, AiAnalysisStatus.Blocked)]
    [InlineData(true, AiAnalysisStatus.Failed)]
    public async Task CreateAndUpdate_RouteUnavailableOrBlockedModerationToManagerReview(
        bool update, AiAnalysisStatus status)
    {
        var store = new Store();
        store.AiClient.Response = new(status, Array.Empty<AiFinding>(), "Analysis unavailable.");

        await HandleAsync(store, update, "Updated content", PostType.Warning);

        Assert.Equal(update ? 0 : 1, store.Adds);
        Assert.Equal(1, store.Saves);
        Assert.True(store.Post!.IsHidden);
        Assert.Equal(PostModerationStatus.PendingReview, store.Post.ModerationStatus);
        Assert.Equal("Updated content", store.Post.Content);
        Assert.Equal(PostType.Warning, store.Post.Type);

        if (status == AiAnalysisStatus.Failed)
        {
            var log = Assert.Single(store.AuditLogs);
            Assert.Equal("AI_MODERATION_FAILED", log.EventType);
            Assert.Equal(SystemLogLevel.Error, log.Level);
            var alert = Assert.Single(store.AdminGeminiFailures);
            Assert.Equal("POST", alert.ContentType);
            Assert.Equal("AI_ANALYSIS_FAILED", alert.ErrorCode);
        }
    }

    [Theory]
    [InlineData(false, "http", "HTTP_429")]
    [InlineData(true, "http", "HTTP_429")]
    [InlineData(false, "timeout", "TIMEOUT")]
    [InlineData(true, "timeout", "TIMEOUT")]
    [InlineData(false, "json", "INVALID_JSON")]
    [InlineData(true, "json", "INVALID_JSON")]
    [InlineData(false, "invalid", "INVALID_RESPONSE")]
    [InlineData(true, "invalid", "INVALID_RESPONSE")]
    public async Task CreateAndUpdate_RouteProviderFailureToManagerQueueLogSystemErrorAndNotifyAdmins(
        bool update, string failureKind, string expectedErrorCode)
    {
        var store = new Store();
        store.AiClient.Failure = failureKind switch
        {
            "http" => new HttpRequestException("Rate limited.", null, HttpStatusCode.TooManyRequests),
            "timeout" => new TaskCanceledException("Provider timeout."),
            "json" => new JsonException("Invalid provider JSON."),
            "invalid" => new InvalidDataException("Invalid provider response."),
            _ => throw new ArgumentOutOfRangeException(nameof(failureKind))
        };

        await HandleAsync(store, update, "Updated content", PostType.Tip);

        Assert.Equal(update ? 0 : 1, store.Adds);
        Assert.Equal(1, store.Saves);
        Assert.True(store.Post!.IsHidden);
        Assert.Equal(PostModerationStatus.PendingReview, store.Post.ModerationStatus);
        Assert.Equal("Updated content", store.Post.Content);
        Assert.Equal(PostType.Tip, store.Post.Type);

        if (update)
            Assert.Equal(1, store.ManagerPostUpdatedAlerts);
        else
            Assert.Contains(store.Post.Id, store.ManagerPendingPostIds);

        var log = Assert.Single(store.AuditLogs);
        Assert.Equal("AI_MODERATION_FAILED", log.EventType);
        Assert.Equal(SystemLogLevel.Error, log.Level);
        Assert.Contains(expectedErrorCode, log.Message);

        var alert = Assert.Single(store.AdminGeminiFailures);
        Assert.Equal("POST", alert.ContentType);
        Assert.Equal(store.Post.Id, alert.ContentId);
        Assert.Equal(expectedErrorCode, alert.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RequestCancellationIsPreservedWithoutSaving(bool update)
    {
        var store = new Store();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var failure = new OperationCanceledException(cancellation.Token);
        store.AiClient.Failure = failure;

        var exception = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            HandleAsync(store, update, "New content", PostType.Tip, cancellationToken: cancellation.Token));

        Assert.Same(failure, exception);
        Assert.Equal(0, store.Adds);
        Assert.Equal(0, store.Saves);
        Assert.Equal("Original", store.Post!.Content);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateAndUpdate_PreservePostContextAndCancellation(bool update)
    {
        var store = new Store();
        using var cancellation = new CancellationTokenSource();
        const string content = "  Cảnh báo lừa đảo: không chuyển phí giữ chỗ.\r\n  ";

        await HandleAsync(store, update, content, PostType.Warning, cancellationToken: cancellation.Token);

        Assert.Equal("POST", store.AiClient.LastContentType);
        Assert.Equal(cancellation.Token, store.AiClient.LastCancellationToken);
        using var input = JsonDocument.Parse(store.AiClient.LastText!);
        Assert.Equal("Warning", input.RootElement.GetProperty("postType").GetString());
        Assert.Equal(content, input.RootElement.GetProperty("content").GetString());
        Assert.Equal(content, store.Post!.Content);
        Assert.Equal(1, store.AiClient.Calls);
    }

    [Fact]
    public async Task Update_DoesNotUnhidePostAfterCleanAnalysis()
    {
        var store = new Store();
        store.Post!.IsHidden = true;

        await HandleAsync(store, true, "Updated content", PostType.Tip);

        Assert.True(store.Post.IsHidden);
        Assert.Equal(1, store.Saves);
    }

    private static async Task HandleAsync(
        Store store, bool update, string? content, PostType? type, string userId = "author",
        CancellationToken cancellationToken = default)
    {
        var analyzer = new AnalyzeContentPostHandler(store.AiClient, store);
        if (update)
        {
            var result = await new UpdatePostHandler(store, store, new UpdatePostCommandValidator(), analyzer, store, store)
                .HandleAsync(1, new() { Content = content, Type = type }, userId, cancellationToken);
            Assert.True(result.IsSuccess);
        }
        else
        {
            var result = await new CreatePostHandler(store, store, new CreatePostCommandValidator(), analyzer, store, store)
                .HandleAsync(new() { Content = content, Type = type }, userId, cancellationToken);
            Assert.True(result.IsSuccess);
            Assert.Equal(10, result.Value.Id);
        }
    }

    private sealed class Store : IPostRepository, IUnitOfWork, IContentModerationPolicyRepository, ISystemAudit, IModerationNotificationService
    {
        public List<SystemLog> AuditLogs { get; } = [];
        public List<long> ManagerPendingPostIds { get; } = [];
        public int ManagerPostUpdatedAlerts { get; private set; }
        public List<(string ContentType, long ContentId, string ErrorCode, string ErrorSummary)> AdminGeminiFailures { get; } = [];

        public Task WriteAsync(SystemLog log, CancellationToken cancellationToken = default)
        {
            AuditLogs.Add(log);
            return Task.CompletedTask;
        }

        public Task NotifyManagersPendingJobAsync(long jobId, string jobTitle, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyManagersPendingPostAsync(long postId, string contentSnippet, CancellationToken cancellationToken = default)
        {
            ManagerPendingPostIds.Add(postId);
            return Task.CompletedTask;
        }
        public Task NotifyManagersPostUpdatedByAuthorAsync(long postId, string contentSnippet, PostModerationStatus aiDecisionStatus, PostModerationStatus effectiveStatus, bool isHidden, CancellationToken cancellationToken = default)
        {
            ManagerPostUpdatedAlerts++;
            return Task.CompletedTask;
        }
        public Task NotifyAdminsGeminiFailureAsync(string contentType, long contentId, string contentLabel, string operation, string errorCode, string errorSummary, string? providerDetail, CancellationToken cancellationToken = default)
        {
            AdminGeminiFailures.Add((contentType, contentId, errorCode, errorSummary));
            return Task.CompletedTask;
        }
        public Task NotifyAuthorPostPendingReviewAsync(string authorId, long postId, string contentSnippet, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyRecruiterJobPendingReviewAsync(string recruiterId, long jobId, string jobTitle, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyRecruiterJobModeratedAsync(string recruiterId, long jobId, string jobTitle, string decision, string? note, string? managerId = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyAuthorPostModeratedAsync(string authorId, long postId, string contentSnippet, bool isHidden, string? reason, string? managerId = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<IReadOnlyList<ModerationRule>> GetActiveAsync(ModerationRuleRuleScope scope, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ModerationRule>>([new() { Id = 1, RuleScope = ModerationRuleRuleScope.Post, ConfidenceThreshold = 90m, ModerationAction = ModerationRuleModerationAction.PendingReview }]);
        public AiClientStub AiClient { get; } = new();

        public Post? Post { get; set; } = new()
        {
            Id = 1, UserId = "author", Content = "Original", Type = PostType.Experience
        };

        public int Reads { get; private set; }
        public int Adds { get; private set; }
        public int Saves { get; private set; }

        public Task<Post?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
        {
            Reads++;
            return Task.FromResult(Post?.Id == id ? Post : null);
        }

        public Task AddAsync(Post post, CancellationToken cancellationToken = default)
        {
            Adds++;
            post.Id = 10;
            Post = post;
            return Task.CompletedTask;
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Saves++;
            return Task.FromResult(1);
        }

        public Task<IReadOnlyList<PostItemDto>> GetCommunityPostsAsync(long? afterId, int take,
            CommunityPostFilters filters, bool canManage, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PostItemDto?> GetPostDetailAsync(long id, bool canManage, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void DeletePost(Post post) => throw new NotSupportedException();
        public Task<PostLike?> GetLikeAsync(long postId, string currentUserId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddLikeAsync(PostLike postlike, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task EnsureLikeAsync(long postId, string userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void RemoveLike(PostLike postLike) => throw new NotSupportedException();
        public Task AddCommentAsync(PostComment comment, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PostComment?> GetCommentAsync(long postId, long commentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PostCommentDto>> GetPostCommentsAsync(long postId, long? afterId, int take, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class AiClientStub : IAIClient
    {
        public AiModerationResult Response { get; set; } =
            new(AiAnalysisStatus.Success, Array.Empty<AiFinding>(), "No violations detected.");
        public Exception? Failure { get; set; }
        public int Calls { get; private set; }
        public string? LastContentType { get; private set; }
        public string? LastText { get; private set; }
        public CancellationToken LastCancellationToken { get; private set; }

        public Task<AiModerationResult> ModerateContentAsync(
            string contentType, string text, CancellationToken cancellationToken = default)
        {
            Calls++;
            LastContentType = contentType;
            LastText = text;
            LastCancellationToken = cancellationToken;
            return Failure is null
                ? Task.FromResult(Response)
                : Task.FromException<AiModerationResult>(Failure);
        }

        public Task<AiScreeningResult> ScreenApplicationAsync(
            string cvText, string jobDescription, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
