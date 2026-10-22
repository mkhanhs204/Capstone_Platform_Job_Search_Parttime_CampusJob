using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CampusJob.Application.Common.Exceptions;


namespace CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicyStatus
{
    public class UpdateAIModerationPolicyStatusValidator
    {
        public void Validate(UpdateAIModerationPolicyStatusCommand command)
        {
            var errors = new Dictionary<string, string[]>();

            if (command.Id <= 0)
            {
                errors[nameof(command.Id)] =
                    new[] { "ID policy phải lớn hơn 0." };
            }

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
