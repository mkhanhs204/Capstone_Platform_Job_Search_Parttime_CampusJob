using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Users.Queries.GetUserAccounts;

public class GetUserAccountsValidator
{
    public void Validate(GetUserAccountsQuery query)
    {
        var errors = new Dictionary<string, string[]>();

        if (query.PageNumber < 1)
        {
            errors[nameof(query.PageNumber)] = new[] { "PageNumber must be greater than or equal to 1." };
        }

        if (query.PageSize < 1 || query.PageSize > 100)
        {
            errors[nameof(query.PageSize)] = new[] { "PageSize must be between 1 and 100." };
        }

        if (query.PageNumber > 0 && query.PageSize > 0 &&
            ((long)query.PageNumber - 1) * query.PageSize > int.MaxValue)
        {
            errors[nameof(query.PageNumber)] = new[] { "PageNumber requested is too large." };
        }

        if (query.Search?.Trim().Length > 255)
        {
            errors[nameof(query.Search)] = new[] { "Search keyword must not exceed 255 characters." };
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
                errors[nameof(query.Role)] = new[] { "Invalid role." };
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
                errors[nameof(query.Status)] = new[] { "Invalid account status." };
            }
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
