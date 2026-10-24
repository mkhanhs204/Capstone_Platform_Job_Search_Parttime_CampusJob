using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using System.Text;
using System.Threading.Tasks;
using CampusJob.Application.Common.Exceptions;


namespace CampusJob.Application.Features.Users.Commands.UpdateUserAccount
{
    public class UpdateUserAccountValidator
    {
        public void Validate(UpdateUserAccountCommand command)
        {
            var errors = new Dictionary<string, string[]>();

            // 1. ID tài khoản
            if (string.IsNullOrWhiteSpace(command.UserId))
            {
                errors[nameof(command.UserId)] =
                    new[] { "ID tài khoản không được để trống." };
            }
            else if (command.UserId.Length > 50)
            {
                errors[nameof(command.UserId)] =
                    new[] { "ID tài khoản không được vượt quá 50 ký tự." };
            }

            // 2. Tên đăng nhập
            if (string.IsNullOrWhiteSpace(command.Username))
            {
                errors[nameof(command.Username)] =
                    new[] { "Tên đăng nhập không được để trống." };
            }
            else if (command.Username.Trim().Length > 50)
            {
                errors[nameof(command.Username)] =
                    new[] { "Tên đăng nhập không được vượt quá 50 ký tự." };
            }

            // 3. Email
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

            // 4. Họ tên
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

            // 5. Số điện thoại: không bắt buộc
            if (command.PhoneNumber?.Trim().Length > 20)
            {
                errors[nameof(command.PhoneNumber)] =
                    new[] { "Số điện thoại không được vượt quá 20 ký tự." };
            }

            // 6. Ngày sinh: không được nằm trong tương lai
            var todayInVietnam = DateOnly.FromDateTime(
                DateTime.UtcNow.AddHours(7)
            );

            if (command.DateOfBirth.HasValue &&
                command.DateOfBirth.Value > todayInVietnam)
            {
                errors[nameof(command.DateOfBirth)] =
                    new[] { "Ngày sinh không được lớn hơn ngày hiện tại." };
            }

            // 7. Giới tính: nếu có thì phải thuộc enum đã định nghĩa
            if (command.Gender.HasValue &&
                !Enum.IsDefined(
                    typeof(CampusJob.Domain.Enums.Gender),
                    command.Gender.Value))
            {
                errors[nameof(command.Gender)] =
                    new[] { "Giới tính không hợp lệ." };
            }

            if (errors.Count > 0)
            {
                throw new ValidationException(errors);
            }
        }
    }
}
