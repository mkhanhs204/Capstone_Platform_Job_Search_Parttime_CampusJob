using CampusJob.Application.Features.Community.Validation;

namespace CampusJob.Application.Features.Community.Commands.UpdateComment;

public sealed class UpdateCommentCommandValidator
{
    public void Validate(UpdateCommentCommand command)
    {
        CommentInputRules.ValidateContent(command.Content);
    }
}
