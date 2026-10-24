using System.Net.Mail;
using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Users.Commands.UpdateUserAccount;

public class UpdateUserAccountValidator
{
    public void Validate(UpdateUserAccountCommand command)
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

        // 2. Username
        if (string.IsNullOrWhiteSpace(command.Username))
        {
            errors[nameof(command.Username)] = new[] { "Username is required." };
        }
        else if (command.Username.Trim().Length > 50)
        {
            errors[nameof(command.Username)] = new[] { "Username must not exceed 50 characters." };
        }

        // 3. Email
        if (string.IsNullOrWhiteSpace(command.Email))
        {
            errors[nameof(command.Email)] = new[] { "Email is required." };
        }
        else
        {
            var email = command.Email.Trim();

            if (email.Length > 100)
            {
                errors[nameof(command.Email)] = new[] { "Email must not exceed 100 characters." };
            }
            else if (!MailAddress.TryCreate(email, out var address) || address.Address != email)
            {
                errors[nameof(command.Email)] = new[] { "Invalid email format." };
            }
        }

        // 4. Full name
        if (string.IsNullOrWhiteSpace(command.FullName))
        {
            errors[nameof(command.FullName)] = new[] { "Full name is required." };
        }
        else if (command.FullName.Trim().Length > 100)
        {
            errors[nameof(command.FullName)] = new[] { "Full name must not exceed 100 characters." };
        }

        // 5. Phone number: optional
        if (command.PhoneNumber?.Trim().Length > 20)
        {
            errors[nameof(command.PhoneNumber)] = new[] { "Phone number must not exceed 20 characters." };
        }

        // 6. Date of birth: cannot be in the future
        var todayInVietnam = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

        if (command.DateOfBirth.HasValue && command.DateOfBirth.Value > todayInVietnam)
        {
            errors[nameof(command.DateOfBirth)] = new[] { "Date of birth cannot be in the future." };
        }

        // 7. Gender: if provided, must be a defined enum value
        if (command.Gender.HasValue && !Enum.IsDefined(typeof(CampusJob.Domain.Enums.Gender), command.Gender.Value))
        {
            errors[nameof(command.Gender)] = new[] { "Invalid gender." };
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
