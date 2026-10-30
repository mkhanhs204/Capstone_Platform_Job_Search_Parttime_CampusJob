using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Community.Commands.CreateComment;
using CampusJob.Application.Features.Community.Commands.UpdateComment;
using CampusJob.Application.Features.Community.Commands.DeleteComment;
using CampusJob.Application.Features.Community.DTOs;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Tests;

public class CommentHandlerTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public async Task Create_RejectsBlankContent(string? content)
    {
        var store = new Store();
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            new CreateCommentHandler(store, store, new CreateCommentCommandValidator()).HandleAsync(1, new() { Content = content }, "author"));
        Assert.Same(ErrorCode.CommentContentRequired, ex.ErrorCode);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task Create_EnforcesLengthBoundaryAndStoresAuthor()
    {
        var store = new Store();
        var handler = new CreateCommentHandler(store, store, new CreateCommentCommandValidator());
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(1, new() { Content = new string('a', 200 + 1) }, "author"));
        Assert.Same(ErrorCode.CommentContentTooLong, ex.ErrorCode);
        var result = await handler.HandleAsync(1, new() { Content = new string('a', 200) }, "author");
        Assert.Equal(10, result.Value);
        Assert.Equal("author", store.Comment!.UserId);
        Assert.Equal(1, store.Comment.PostId);
        Assert.Equal(1, store.Saves);
    }

    [Fact]
    public async Task Create_RejectsHiddenMissingPostAndMissingUser()
    {
        var store = new Store();
        var handler = new CreateCommentHandler(store, store, new CreateCommentCommandValidator());
        var command = new CreateCommentCommand { Content = "Hello" };
        var auth = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(1, command, ""));
        Assert.Same(ErrorCode.AuthenticationRequired, auth.ErrorCode);
        store.Post!.IsHidden = true;
        var hidden = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(1, command, "author"));
        Assert.Same(ErrorCode.PostIsHidden, hidden.ErrorCode);
        store.Post = null;
        var missing = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(1, command, "author"));
        Assert.Same(ErrorCode.CommunityPostNotFound, missing.ErrorCode);
        Assert.Equal(0, store.Saves);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EditAndDelete_RejectOtherAuthors(bool delete)
    {
        var store = WithComment();
        var ex = await Assert.ThrowsAsync<AppException>(async () =>
        {
            if (delete)
                await new DeleteCommentHandler(store, store).HandleAsync(1, 10, "other");
            else
                await new UpdateCommentHandler(store, store, new UpdateCommentCommandValidator()).HandleAsync(1, 10, new() { Content = "New" }, "other");
        });
        Assert.Same(ErrorCode.CommentForbidden, ex.ErrorCode);
        Assert.Equal("Original", store.Comment!.Content);
        Assert.False(store.Comment.IsDeleted);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task Edit_ValidatesContentAndUpdatesOwnedComment()
    {
        var store = WithComment();
        var handler = new UpdateCommentHandler(store, store, new UpdateCommentCommandValidator());
        foreach (var content in new[] { "", new string('a', 200 + 1) })
            await Assert.ThrowsAsync<AppException>(() =>
                handler.HandleAsync(1, 10, new() { Content = content }, "author"));
        store.Post!.IsHidden = true;
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(1, 10, new() { Content = "New" }, "author"));
        Assert.Same(ErrorCode.PostIsHidden, ex.ErrorCode);
        Assert.Equal(0, store.Saves);
        store.Post.IsHidden = false;
        await handler.HandleAsync(1, 10, new() { Content = "New" }, "author");
        Assert.Equal("New", store.Comment!.Content);
        Assert.Equal(1, store.Saves);
    }

    [Fact]
    public async Task DeletedOrWrongPostComment_CannotBeModified()
    {
        var store = WithComment();
        var handler = new UpdateCommentHandler(store, store, new UpdateCommentCommandValidator());
        var wrongPost = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(2, 10, new() { Content = "New" }, "author"));
        Assert.Same(ErrorCode.CommentNotFound, wrongPost.ErrorCode);
        store.Comment!.IsDeleted = true;
        var deleted = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(1, 10, new() { Content = "New" }, "author"));
        Assert.Same(ErrorCode.CommentNotFound, deleted.ErrorCode);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task Delete_SoftDeletesOwnedCommentEvenOnHiddenPost()
    {
        var store = WithComment();
        store.Post!.IsHidden = true;
        await new DeleteCommentHandler(store, store).HandleAsync(1, 10, "author");
        Assert.True(store.Comment!.IsDeleted);
        Assert.Equal("Original", store.Comment.Content);
        Assert.Equal(1, store.Saves);
    }

    private static Store WithComment() => new()
    {
        Comment = new PostComment { Id = 10, PostId = 1, UserId = "author", Content = "Original" }
    };

    private sealed class Store : IPostRepository, IUnitOfWork
    {
        public Task<PostItemDto?> GetPostDetailAsync(long id, bool canManage, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Post? Post { get; set; } = new() { Id = 1 };
        public PostComment? Comment { get; set; }
        public int Saves { get; private set; }

        public Task<Post?> GetByIdAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Post?.Id == id ? Post : null);
        public Task AddCommentAsync(PostComment comment, CancellationToken cancellationToken = default)
        {
            comment.Id = 10;
            Comment = comment;
            return Task.CompletedTask;
        }
        public Task<PostComment?> GetCommentAsync(long postId, long commentId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Comment is { IsDeleted: false } && Comment.PostId == postId && Comment.Id == commentId ? Comment : null);
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Saves++;
            return Task.FromResult(1);
        }
        public Task<IReadOnlyList<PostItemDto>> GetCommunityPostsAsync(long? afterId, int take,
            CommunityPostFilters filters, bool canManage, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PostCommentDto>> GetPostCommentsAsync(long postId, long? afterId, int take, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task AddAsync(Post post, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void DeletePost(Post post) => throw new NotSupportedException();
        public Task<PostLike?> GetLikeAsync(long postId, string currentUserId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddLikeAsync(PostLike postlike, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task EnsureLikeAsync(long postId, string userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void RemoveLike(PostLike postLike) => throw new NotSupportedException();
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
