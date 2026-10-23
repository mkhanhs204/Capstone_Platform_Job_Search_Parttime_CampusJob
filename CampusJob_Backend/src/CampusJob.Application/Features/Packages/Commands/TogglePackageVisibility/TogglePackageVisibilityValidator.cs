using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Packages.Commands.TogglePackageVisibility;

public class TogglePackageVisibilityValidator
{
    public void Validate(TogglePackageVisibilityCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (command.Id <= 0)
        {
            errors[nameof(command.Id)] = new[] { "Package ID is invalid." };
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
