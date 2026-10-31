using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Users.Commands.UpdateUserAccountStatus;

public class UpdateUserAccountStatusValidator
{
    public void Validate(UpdateUserAccountStatusCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        // 1. User ID
        if (string.IsNullOrWhiteSpace(command.UserId))
        {
            errors[nameof(command.UserId)] = new[] { "User ID is required." };
        }
        else if (command.UserId.Length > 50)
        {
            errors[nameof(command.UserId)] = new[] { "User ID must not exceed 50 characters." };
        }

        // 2. Status
        if (string.IsNullOrWhiteSpace(command.Status))
        {
            errors[nameof(command.Status)] = new[] { "Account status is required." };
        }
        else
        {
            var allowedStatuses = new[]
            {
                "ACTIVE",
                "PENDING_VERIFICATION",
                "SUSPENDED",
                "BLOCKED",
                "DEACTIVATED"
            };

            var status = command.Status.Trim().ToUpperInvariant();

            if (!allowedStatuses.Contains(status))
            {
                errors[nameof(command.Status)] = new[] { "Invalid account status." };
            }
        }

        // 3. Reason
        if (string.IsNullOrWhiteSpace(command.Reason))
        {
            errors[nameof(command.Reason)] = new[] { "Reason is required." };
        }
        else if (command.Reason.Trim().Length > 1000)
        {
            errors[nameof(command.Reason)] = new[] { "Reason must not exceed 1000 characters." };
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
