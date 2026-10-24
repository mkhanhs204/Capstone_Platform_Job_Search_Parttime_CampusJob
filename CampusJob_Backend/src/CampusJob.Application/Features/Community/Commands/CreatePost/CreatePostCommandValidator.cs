using CampusJob.Application.Features.Community.Validation;

namespace CampusJob.Application.Features.Community.Commands.CreatePost;

public class CreatePostCommandValidator
{
    public void Validate(CreatePostCommand command)
    {
        PostInputRules.ValidateContent(command.Content);
        PostInputRules.ValidateType(command.Type);
    }
}
