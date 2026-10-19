using CampusJob.Application.Features.Community.Validation;

namespace CampusJob.Application.Features.Community.Commands.CreateComment;

public sealed class CreateCommentCommandValidator
{
    public void Validate(CreateCommentCommand command)
    {
        CommentInputRules.ValidateContent(command.Content);
    }
}
