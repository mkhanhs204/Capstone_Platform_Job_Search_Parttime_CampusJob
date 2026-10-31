using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Authentication;

namespace CampusJob.Application.Features.Users.Commands.CreateUserAccount;

public class CreateUserAccountValidator
{
    public void Validate(CreateUserAccountCommand command)
    {
        var errors = UserAccountValidationRules.ValidateProfile(
            command.Username, command.Email, command.FullName, command.PhoneNumber);

        if (string.IsNullOrWhiteSpace(command.Password))
        {
            errors[nameof(command.Password)] = ["Vui lòng nhập mật khẩu."];
        }
        else if (!AuthValidationRules.IsStrongPassword(command.Password))
        {
            errors[nameof(command.Password)] = ["Mật khẩu cần ít nhất 8 ký tự, gồm số và ký tự đặc biệt."];
        }

        if (string.IsNullOrWhiteSpace(command.Role))
        {
            errors[nameof(command.Role)] = ["Vui lòng chọn vai trò hợp lệ."];
        }
        else
        {
            var allowedRoles = new[] { "MANAGER", "JOBSEEKER", "RECRUITER" };
            var role = command.Role.Trim().ToUpperInvariant();

            if (!allowedRoles.Contains(role))
            {
                errors[nameof(command.Role)] = ["Chỉ được tạo tài khoản Quản lý, Người tìm việc hoặc Nhà tuyển dụng."];
            }
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
