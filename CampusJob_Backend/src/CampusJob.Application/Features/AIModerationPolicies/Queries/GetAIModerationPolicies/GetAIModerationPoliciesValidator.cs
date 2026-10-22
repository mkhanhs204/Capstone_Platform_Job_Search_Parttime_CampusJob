using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CampusJob.Application.Common.Exceptions;


namespace CampusJob.Application.Features.AIModerationPolicies.Queries.GetAIModerationPolicies
{
    public class GetAIModerationPoliciesValidator
    {
        public void Validate(GetAIModerationPoliciesQuery query)
        {
            var errors = new Dictionary<string, string[]>();

            // Tìm kiếm không bắt buộc, giới hạn tối đa 100 ký tự.
            if (query.Search?.Trim().Length > 100)
            {
                errors[nameof(query.Search)] =
                    new[] { "Từ khóa tìm kiếm không được vượt quá 100 ký tự." };
            }

            // Không truyền scope hoặc để trống thì không lọc theo scope.
            if (!string.IsNullOrWhiteSpace(query.Scope))
            {
                var scope = query.Scope.Trim().ToUpperInvariant();

                var allowedScopes = new[]
                {
                "JOB",
                "POST",
                "COMMENT",
                "REVIEW",
                "ALL"
            };

                if (!allowedScopes.Contains(scope))
                {
                    errors[nameof(query.Scope)] =
                        new[]
                        {
                        "Scope phải là JOB, POST, COMMENT, REVIEW hoặc ALL."
                        };
                }
            }

            if (query.PageNumber < 1)
            {
                errors[nameof(query.PageNumber)] =
                    new[] { "Số trang phải lớn hơn hoặc bằng 1." };
            }

            if (query.PageSize < 1 || query.PageSize > 100)
            {
                errors[nameof(query.PageSize)] =
                    new[] { "Số phần tử mỗi trang phải từ 1 đến 100." };
            }

            // EF Core Skip nhận int, nên cần giới hạn số bản ghi bỏ qua.
            if (query.PageNumber >= 1 &&
                query.PageSize >= 1 &&
                query.PageSize <= 100)
            {
                var skip = ((long)query.PageNumber - 1) * query.PageSize;

                if (skip > int.MaxValue)
                {
                    errors[nameof(query.PageNumber)] =
                        new[] { "Số trang vượt quá giới hạn hỗ trợ." };
                }
            }

            if (errors.Count > 0)
            {
                throw new ValidationException(errors);
            }
        }
    }
}
