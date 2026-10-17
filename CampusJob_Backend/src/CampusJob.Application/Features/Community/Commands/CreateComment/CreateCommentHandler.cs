using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.Community.Commands.CreateComment;

public sealed class CreateCommentHandler(
    IPostRepository posts, IUnitOfWork unitOfWork, CreateCommentCommandValidator validator)
{
    public async Task<Result<long>> HandleAsync(long postId, CreateCommentCommand command,
        string currentUserId, CancellationToken cancellationToken = default)
    {
        AuthenticationRules.RequireUser(currentUserId);
        validator.Validate(command);
        var post = await posts.GetByIdAsync(postId, cancellationToken)
            ?? throw new AppException(ErrorCode.CommunityPostNotFound);
        if (post.IsHidden)
            throw new AppException(ErrorCode.PostIsHidden);

        var comment = new PostComment
        {
            PostId = postId,
            UserId = currentUserId,
            Content = command.Content!
        };
        await posts.AddCommentAsync(comment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<long>.Success(comment.Id);
    }
}
