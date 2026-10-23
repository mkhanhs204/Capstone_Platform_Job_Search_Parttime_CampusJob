using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicyStatus;

public class UpdateAIModerationPolicyStatusValidator
{
    public void Validate(UpdateAIModerationPolicyStatusCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (command.Id <= 0)
        {
            errors[nameof(command.Id)] = new[] { "Policy ID must be greater than 0." };
        }

        if (!command.IsActive.HasValue)
        {
            errors[nameof(command.IsActive)] = new[] { "Policy active status is required." };
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
