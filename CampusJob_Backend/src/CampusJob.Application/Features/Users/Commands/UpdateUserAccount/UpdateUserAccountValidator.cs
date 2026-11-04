using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Users.Commands.UpdateUserAccount;

public class UpdateUserAccountValidator
{
    public void Validate(UpdateUserAccountCommand command)
    {
        var errors = UserAccountValidationRules.ValidateProfile(
            command.Username, command.Email, command.FullName, command.PhoneNumber);

        if (command.Role != null && !new[] { "MANAGER", "JOBSEEKER", "RECRUITER" }
            .Contains(command.Role.Trim().ToUpperInvariant()))
        {
            errors[nameof(command.Role)] = ["Chỉ được chọn vai trò Quản lý, Người tìm việc hoặc Nhà tuyển dụng."];
        }

        // 1. User ID
        if (command.Reason?.Trim().Length > 1000)
            errors[nameof(command.Reason)] = ["Lý do không được vượt quá 1000 ký tự."];

        if (string.IsNullOrWhiteSpace(command.UserId))
        {
            errors[nameof(command.UserId)] = new[] { "User ID is required." };
        }
        else if (command.UserId.Length > 50)
        {
            errors[nameof(command.UserId)] = new[] { "User ID must not exceed 50 characters." };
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
