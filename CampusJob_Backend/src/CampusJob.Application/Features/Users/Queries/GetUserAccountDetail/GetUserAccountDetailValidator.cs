using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Users.Queries.GetUserAccountDetail;

public class GetUserAccountDetailValidator
{
    public void Validate(GetUserAccountDetailQuery query)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(query.UserId))
        {
            errors[nameof(query.UserId)] = new[] { "User ID is required." };
        }
        else if (query.UserId.Length > 50)
        {
            errors[nameof(query.UserId)] = new[] { "User ID must not exceed 50 characters." };
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
