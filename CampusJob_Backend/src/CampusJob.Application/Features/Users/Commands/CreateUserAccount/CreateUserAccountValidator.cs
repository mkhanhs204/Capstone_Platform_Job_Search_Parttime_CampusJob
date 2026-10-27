using System.Net.Mail;
using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Users.Commands.CreateUserAccount;

public class CreateUserAccountValidator
{
    public void Validate(CreateUserAccountCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(command.Username))
        {
            errors.Add(nameof(command.Username), new[] { "Username is required." });
        }
        else if (command.Username.Trim().Length > 50)
        {
            errors.Add(nameof(command.Username), new[] { "Username must not exceed 50 characters." });
        }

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

        if (string.IsNullOrWhiteSpace(command.FullName))
        {
            errors[nameof(command.FullName)] = new[] { "Full name is required." };
        }
        else if (command.FullName.Trim().Length > 100)
        {
            errors[nameof(command.FullName)] = new[] { "Full name must not exceed 100 characters." };
        }

        if (command.PhoneNumber?.Trim().Length > 20)
        {
            errors[nameof(command.PhoneNumber)] = new[] { "Phone number must not exceed 20 characters." };
        }

        if (string.IsNullOrWhiteSpace(command.Password))
        {
            errors[nameof(command.Password)] = new[] { "Password is required." };
        }
        else if (command.Password.Length < 6)
        {
            errors[nameof(command.Password)] = new[] { "Password must be at least 6 characters." };
        }

        if (string.IsNullOrWhiteSpace(command.Role))
        {
            errors[nameof(command.Role)] = new[] { "Role is required." };
        }
        else
        {
            var allowedRoles = new[] { "MANAGER", "JOBSEEKER", "RECRUITER" };
            var role = command.Role.Trim().ToUpperInvariant();

            if (!allowedRoles.Contains(role))
            {
                errors[nameof(command.Role)] = new[] { "Only MANAGER, JOBSEEKER, or RECRUITER roles can be created." };
            }
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
