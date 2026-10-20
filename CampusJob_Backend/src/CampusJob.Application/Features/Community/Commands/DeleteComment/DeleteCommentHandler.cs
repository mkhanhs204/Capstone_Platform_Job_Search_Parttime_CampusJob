using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;

namespace CampusJob.Application.Features.Community.Commands.DeleteComment;

public sealed class DeleteCommentHandler(IPostRepository posts, IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(long postId, long commentId,
        string currentUserId, CancellationToken cancellationToken = default)
    {
        AuthenticationRules.RequireUser(currentUserId);
        var comment = await posts.GetCommentAsync(postId, commentId, cancellationToken)
            ?? throw new AppException(ErrorCode.CommentNotFound);
        if (comment.UserId != currentUserId)
            throw new AppException(ErrorCode.CommentForbidden);

        comment.IsDeleted = true;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
