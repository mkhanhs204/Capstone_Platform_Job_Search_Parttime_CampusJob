using CampusJob.Application.Common.Exceptions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Users.Queries.GetUserAccounts
{
    public class GetUserAccountsValidator
    {
        public void Validate(GetUserAccountsQuery query) {
            var errors = new Dictionary<string, string[]>();


            if (query.PageNumber < 1)
            {
                errors[nameof(query.PageNumber)] =
                    new[] { "Số trang phải lớn hơn hoặc bằng 1." };
            }

            if (query.PageSize < 1 || query.PageSize > 100)
            {
                errors[nameof(query.PageSize)] =
                    new[] { "Số tài khoản mỗi trang phải từ 1 đến 100." };
            }

            if (query.PageNumber > 0 && query.PageSize > 0 &&
            ((long)query.PageNumber - 1) * query.PageSize > int.MaxValue)
            {
                errors[nameof(query.PageNumber)] =
                    new[] { "Số trang yêu cầu quá lớn." };
            }

            if (query.Search?.Trim().Length > 255)
            {
                errors[nameof(query.Search)] =
                    new[] { "Từ khóa tìm kiếm không được vượt quá 255 ký tự." };
            }

            if (!string.IsNullOrWhiteSpace(query.Role))
            {
                var validRoles = new[]
                {
                "ADMIN",
                "MANAGER",
                "JOBSEEKER",
                "RECRUITER"
            };

                var role = query.Role.Trim().ToUpperInvariant();

                if (!validRoles.Contains(role))
                {
                    errors[nameof(query.Role)] =
                        new[] { "Vai trò không hợp lệ." };
                }
            }

            if (!string.IsNullOrWhiteSpace(query.Status))
            {
                var validStatuses = new[]
                {
                "PENDING_VERIFICATION",
                "ACTIVE",
                "SUSPENDED",
                "BLOCKED",
                "DEACTIVATED"
            };

                var status = query.Status.Trim().ToUpperInvariant();

                if (!validStatuses.Contains(status))
                {
                    errors[nameof(query.Status)] =
                        new[] { "Trạng thái tài khoản không hợp lệ." };
                }
            }

            if (errors.Count > 0)
            {
                throw new ValidationException(errors);
            }
        }
    }
}
