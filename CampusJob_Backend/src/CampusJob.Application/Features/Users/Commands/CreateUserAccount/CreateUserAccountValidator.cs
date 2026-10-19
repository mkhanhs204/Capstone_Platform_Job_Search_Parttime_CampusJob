using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using System.Text;
using System.Threading.Tasks;
using CampusJob.Application.Common.Exceptions;


namespace CampusJob.Application.Features.Users.Commands.CreateUserAccount
{
    public class CreateUserAccountValidator
    {
        public void Validate(CreateUserAccountCommand command)
        {
            var errors = new Dictionary<string, string[]>();
            if (string.IsNullOrWhiteSpace(command.Username))
            {
                errors.Add(nameof(command.Username), new[] { "Tên đăng nhập không được để trống." });
            }
            else if (command.Username.Trim().Length > 50)
            {
                errors.Add(nameof(command.Username), new[] { "Tên đăng nhập không được vượt quá 50 ký tự." });
            }

            if (string.IsNullOrWhiteSpace(command.Email))
            {
                errors[nameof(command.Email)] =
                    new[] { "Email không được để trống." };
            }
            else
            {
                var email = command.Email.Trim();

                if (email.Length > 100)
                {
                    errors[nameof(command.Email)] =
                        new[] { "Email không được vượt quá 100 ký tự." };
                }
                else if (!MailAddress.TryCreate(email, out var address) ||
                    address.Address != email)
                {
                    errors[nameof(command.Email)] =
                        new[] { "Email không đúng định dạng." };
                }
            }

            if (string.IsNullOrWhiteSpace(command.FullName))
            {
                errors[nameof(command.FullName)] =
                    new[] { "Họ tên không được để trống." };
            }
            else if (command.FullName.Trim().Length > 100)
            {
                errors[nameof(command.FullName)] =
                    new[] { "Họ tên không được vượt quá 100 ký tự." };
            }

            if (command.PhoneNumber?.Trim().Length > 20)
            {
                errors[nameof(command.PhoneNumber)] =
                    new[] { "Số điện thoại không được vượt quá 20 ký tự." };
            }

            if (string.IsNullOrWhiteSpace(command.Password))
            {
                errors[nameof(command.Password)] =
                    new[] { "Mật khẩu không được để trống." };
            }
            else if (command.Password.Length < 6)
            {
                errors[nameof(command.Password)] =
                    new[] { "Mật khẩu phải có ít nhất 6 ký tự." };
            }

            if (string.IsNullOrWhiteSpace(command.Role))
            {
                errors[nameof(command.Role)] =
                    new[] { "Vai trò không được để trống." };
            }
            else
            {
                var allowedRoles = new[]
                {
                "MANAGER",
                "JOBSEEKER",
                "RECRUITER"
            };

                var role = command.Role.Trim().ToUpperInvariant();

                if (!allowedRoles.Contains(role))
                {
                    errors[nameof(command.Role)] =
                        new[]
                        {
                        "Chỉ được tạo tài khoản Manager, Job Seeker hoặc Recruiter."
                        };
                }
            }

            if (errors.Count > 0)
            {
                throw new ValidationException(errors);
            }
        }
    }
}
