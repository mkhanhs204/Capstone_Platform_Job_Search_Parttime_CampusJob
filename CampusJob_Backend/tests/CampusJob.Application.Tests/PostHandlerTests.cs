using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Community.Constants;
using CampusJob.Application.Features.Community.Commands.CreatePost;
using CampusJob.Application.Features.Community.Commands.UpdatePost;
using CampusJob.Application.Features.Community.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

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
            yield return new object?[] { update, new string('a', PostConstraints.MaxContentLength + 1), PostType.Experience, ErrorCode.CommunityContentTooLong.Code };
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
        var content = " " + new string('a', PostConstraints.MaxContentLength - 2) + " ";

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
    }

    [Fact]
    public async Task Update_RejectsOtherAuthorsWithoutChangingPost()
    {
        var store = new Store();

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            HandleAsync(store, true, "Updated", PostType.Tip, "other"));

        Assert.Same(ErrorCode.PostForbidden, exception.ErrorCode);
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
    }

    private static async Task HandleAsync(
        Store store, bool update, string? content, PostType? type, string userId = "author")
    {
        if (update)
        {
            var result = await new UpdatePostHandler(store, store, new UpdatePostCommandValidator())
                .HandleAsync(1, new() { Content = content, Type = type }, userId);
            Assert.True(result.IsSuccess);
        }
        else
        {
            var result = await new CreatePostHandler(store, store, new CreatePostCommandValidator())
                .HandleAsync(new() { Content = content, Type = type }, userId);
            Assert.True(result.IsSuccess);
            Assert.Equal(10, result.Value);
        }
    }

    private sealed class Store : IPostRepository, IUnitOfWork
    {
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

        public Task<IReadOnlyList<PostItemDto>> GetCommunityPostsAsync(long? afterId, int take, CancellationToken cancellationToken = default) => throw new NotSupportedException();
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
}
