using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Packages.Commands.CreatePackage;

public class CreatePackageValidator
{
    public void Validate(CreatePackageCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        // 1. Validate Package Name
        if (string.IsNullOrWhiteSpace(command.Name))
        {
            errors[nameof(command.Name)] = new[] { "Package name is required and cannot be blank." };
        }
        else if (command.Name.Trim().Length > 255)
        {
            errors[nameof(command.Name)] = new[] { "Package name must not exceed 255 characters." };
        }

        // 2. Validate Price
        if (command.Price < 0)
        {
            errors[nameof(command.Price)] = new[] { "Package price must be non-negative (>= 0)." };
        }

        // 3. Validate NormalPostLimit
        if (command.NormalPostLimit.HasValue && command.NormalPostLimit.Value < 0)
        {
            errors[nameof(command.NormalPostLimit)] = new[] { "Normal post limit cannot be negative." };
        }

        // 4. Validate UrgentPostLimit
        if (command.UrgentPostLimit.HasValue && command.UrgentPostLimit.Value < 0)
        {
            errors[nameof(command.UrgentPostLimit)] = new[] { "Urgent post limit cannot be negative." };
        }

        // 5. Validate PostLimits (At least one must be > 0)
        var totalPosts = (command.NormalPostLimit ?? 0) + (command.UrgentPostLimit ?? 0);
        if (totalPosts <= 0)
        {
            errors["PostLimits"] = new[] { "Package must provide at least one posting limit (normal or urgent posts greater than 0)." };
        }

        // 6. Validate Description length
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
