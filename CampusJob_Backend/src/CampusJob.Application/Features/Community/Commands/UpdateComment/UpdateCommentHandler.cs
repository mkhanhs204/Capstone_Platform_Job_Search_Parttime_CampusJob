using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;

namespace CampusJob.Application.Features.Community.Commands.UpdateComment;

public sealed class UpdateCommentHandler(
    IPostRepository posts, IUnitOfWork unitOfWork, UpdateCommentCommandValidator validator)
{
    public async Task<Result> HandleAsync(long postId, long commentId, UpdateCommentCommand command,
        string currentUserId, CancellationToken cancellationToken = default)
    {
        AuthenticationRules.RequireUser(currentUserId);
        var comment = await posts.GetCommentAsync(postId, commentId, cancellationToken)
            ?? throw new AppException(ErrorCode.CommentNotFound);
        if (comment.UserId != currentUserId)
            throw new AppException(ErrorCode.CommentForbidden);
        var post = await posts.GetByIdAsync(postId, cancellationToken)
            ?? throw new AppException(ErrorCode.CommunityPostNotFound);
        if (post.IsHidden)
            throw new AppException(ErrorCode.PostIsHidden);

        validator.Validate(command);
        comment.Content = command.Content!;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
