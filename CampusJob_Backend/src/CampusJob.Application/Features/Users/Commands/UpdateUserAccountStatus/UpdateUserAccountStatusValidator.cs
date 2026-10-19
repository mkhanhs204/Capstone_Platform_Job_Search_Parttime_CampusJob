using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CampusJob.Application.Common.Exceptions;


namespace CampusJob.Application.Features.Users.Commands.UpdateUserAccountStatus
{
    public class UpdateUserAccountStatusValidator
    {
        public void Validate(UpdateUserAccountStatusCommand command)
        {
            var errors = new Dictionary<string, string[]>();

            // 1. Kiểm tra ID tài khoản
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

            // 2. Kiểm tra trạng thái mới
            if (string.IsNullOrWhiteSpace(command.Status))
            {
                errors[nameof(command.Status)] =
                    new[] { "Vui lòng chọn trạng thái tài khoản." };
            }
            else
            {
                var allowedStatuses = new[]
                {
                "ACTIVE",
                "SUSPENDED",
                "BLOCKED",
                "DEACTIVATED"
            };

                var status = command.Status.Trim().ToUpperInvariant();

                if (!allowedStatuses.Contains(status))
                {
                    errors[nameof(command.Status)] =
                        new[] { "Trạng thái không được phép cập nhật thủ công." };
                }
            }

            // 3. Bắt buộc nhập lý do, kể cả khi mở lại tài khoản
            if (string.IsNullOrWhiteSpace(command.Reason))
            {
                errors[nameof(command.Reason)] =
                    new[] { "Vui lòng nhập lý do thay đổi trạng thái." };
            }
            else if (command.Reason.Trim().Length > 1000)
            {
                errors[nameof(command.Reason)] =
                    new[] { "Lý do không được vượt quá 1000 ký tự." };
            }

            if (errors.Count > 0)
            {
                throw new ValidationException(errors);
            }
        }
    }
}
