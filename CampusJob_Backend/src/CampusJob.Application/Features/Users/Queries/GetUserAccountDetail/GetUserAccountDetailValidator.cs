using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CampusJob.Application.Common.Exceptions;


namespace CampusJob.Application.Features.Users.Queries.GetUserAccountDetail
{
    public class GetUserAccountDetailValidator
    {
        public void Validate(GetUserAccountDetailQuery query)
        {
            var errors = new Dictionary<string, string[]>();

            if (string.IsNullOrWhiteSpace(query.UserId))
            {
                errors[nameof(query.UserId)] =
                    new[] { "ID tài khoản không được để trống." };
            }
            else if (query.UserId.Length > 50)
            {
                errors[nameof(query.UserId)] =
                    new[] { "ID tài khoản không được vượt quá 50 ký tự." };
            }

            if (errors.Count > 0)
            {
                throw new ValidationException(errors);
            }
        }
    }
}
