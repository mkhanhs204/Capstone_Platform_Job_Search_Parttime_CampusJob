using CampusJob.Application.Features.Community.Validation;

namespace CampusJob.Application.Features.Community.Commands.UpdatePost;

public class UpdatePostCommandValidator
{
    public void Validate(UpdatePostCommand command)
    {
        PostInputRules.ValidateContent(command.Content);
        PostInputRules.ValidateType(command.Type);
    }
}
