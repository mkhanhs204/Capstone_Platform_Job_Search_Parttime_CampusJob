using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicy
{
    public class UpdateAIModerationPolicyValidator
    {
        public void Validate(UpdateAIModerationPolicyCommand command)
        {
            var errors = new Dictionary<string, string[]>();

            // 1. Kiểm tra ID lấy từ URL.
            if (command.Id <= 0)
            {
                errors[nameof(command.Id)] =
                    new[] { "ID policy phải lớn hơn 0." };
            }

            // 2. Kiểm tra tên policy.
            if (string.IsNullOrWhiteSpace(command.RuleName))
            {
                errors[nameof(command.RuleName)] =
                    new[] { "Tên policy không được để trống." };
            }
            else if (command.RuleName.Trim().Length > 150)
            {
                errors[nameof(command.RuleName)] =
                    new[] { "Tên policy không được vượt quá 150 ký tự." };
            }

            // 3. Kiểm tra phạm vi nội dung.
            if (string.IsNullOrWhiteSpace(command.RuleScope))
            {
                errors[nameof(command.RuleScope)] =
                    new[] { "Phạm vi nội dung không được để trống." };
            }
            else
            {
                var scope = command.RuleScope.Trim().ToUpperInvariant();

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
                    errors[nameof(command.RuleScope)] =
                        new[]
                        {
                        "Phạm vi phải là JOB, POST, COMMENT, REVIEW hoặc ALL."
                        };
                }
            }

            // 4. Kiểm tra ngưỡng tin cậy.
            if (!command.ConfidenceThreshold.HasValue)
            {
                errors[nameof(command.ConfidenceThreshold)] =
                    new[] { "Ngưỡng tin cậy không được để trống." };
            }
            else
            {
                var threshold = command.ConfidenceThreshold.Value;

                if (threshold < 0 || threshold > 100)
                {
                    errors[nameof(command.ConfidenceThreshold)] =
                        new[] { "Ngưỡng tin cậy phải từ 0 đến 100." };
                }
                else if (decimal.Round(threshold, 2) != threshold)
                {
                    errors[nameof(command.ConfidenceThreshold)] =
                        new[]
                        {
                        "Ngưỡng tin cậy chỉ được có tối đa 2 chữ số thập phân."
                        };
                }
            }

            // 5. Kiểm tra hành động kiểm duyệt.
            if (string.IsNullOrWhiteSpace(command.ModerationAction))
            {
                errors[nameof(command.ModerationAction)] =
                    new[] { "Hành động kiểm duyệt không được để trống." };
            }
            else
            {
                var action = command.ModerationAction
                    .Trim()
                    .ToUpperInvariant();

                var allowedActions = new[]
                {
                "FLAG",
                "HIDE",
                "PENDING_REVIEW"
            };

                if (!allowedActions.Contains(action))
                {
                    errors[nameof(command.ModerationAction)] =
                        new[]
                        {
                        "Hành động phải là FLAG, HIDE hoặc PENDING_REVIEW."
                        };
                }
            }

            // 6. Yêu cầu gửi rõ trạng thái bật/tắt.
            if (!command.IsActive.HasValue)
            {
                errors[nameof(command.IsActive)] =
                    new[] { "Vui lòng chọn trạng thái bật hoặc tắt policy." };
            }

            if (errors.Count > 0)
            {
                throw new ValidationException(errors);
            }
        }
    }
}
