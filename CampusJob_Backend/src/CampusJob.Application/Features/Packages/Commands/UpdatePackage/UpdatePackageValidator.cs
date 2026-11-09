using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Packages.Commands.UpdatePackage;

public class UpdatePackageValidator
{
    public void Validate(UpdatePackageCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        // 1. Validate ID
        if (command.Id <= 0)
        {
            errors[nameof(command.Id)] = new[] { "Package ID is invalid." };
        }

        // 2. Validate Package Name
        if (string.IsNullOrWhiteSpace(command.Name))
        {
            errors[nameof(command.Name)] = new[] { "Package name is required and cannot be blank." };
        }
        else if (command.Name.Trim().Length > 255)
        {
            errors[nameof(command.Name)] = new[] { "Package name must not exceed 255 characters." };
        }

        // 3. Validate Price
        if (command.Price < 0)
        {
            errors[nameof(command.Price)] = new[] { "Package price must be non-negative (>= 0)." };
        }

        // 4. Validate NormalPostLimit
        if (command.NormalPostLimit.HasValue && command.NormalPostLimit.Value < 0)
        {
            errors[nameof(command.NormalPostLimit)] = new[] { "Normal post limit cannot be negative." };
        }

        // 5. Validate UrgentPostLimit
        if (command.UrgentPostLimit.HasValue && command.UrgentPostLimit.Value < 0)
        {
            errors[nameof(command.UrgentPostLimit)] = new[] { "Urgent post limit cannot be negative." };
        }

        // 6. Validate PostLimits
        var totalPosts = (command.NormalPostLimit ?? 0) + (command.UrgentPostLimit ?? 0);
        if (totalPosts <= 0)
        {
            errors["PostLimits"] = new[] { "Package must provide at least one posting limit (normal or urgent posts greater than 0)." };
        }

        // 7. Validate Description length
        if (!string.IsNullOrWhiteSpace(command.Description) && command.Description.Trim().Length > 500)
        {
            errors[nameof(command.Description)] = new[] { "Package description must not exceed 500 characters." };
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
