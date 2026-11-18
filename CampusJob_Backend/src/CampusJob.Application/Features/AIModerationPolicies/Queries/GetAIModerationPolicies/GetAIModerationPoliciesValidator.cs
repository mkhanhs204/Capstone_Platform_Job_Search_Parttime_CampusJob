using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.AIModerationPolicies.Queries.GetAIModerationPolicies;

public class GetAIModerationPoliciesValidator
{
    public void Validate(GetAIModerationPoliciesQuery query)
    {
        var errors = new Dictionary<string, string[]>();

        if (query.Search?.Trim().Length > 100)
        {
            errors[nameof(query.Search)] = new[] { "Search keyword must not exceed 100 characters." };
        }

        if (!string.IsNullOrWhiteSpace(query.Scope))
        {
            var scope = query.Scope.Trim().ToUpperInvariant();
            var allowedScopes = new[] { "JOB", "POST", "COMMENT", "REVIEW", "ALL" };

            if (!allowedScopes.Contains(scope))
            {
                errors[nameof(query.Scope)] = new[] { "Scope must be JOB, POST, COMMENT, REVIEW, or ALL." };
            }
        }

        if (!string.IsNullOrWhiteSpace(query.ModerationAction))
        {
            var action = query.ModerationAction.Trim().ToUpperInvariant();
            var allowedActions = new[] { "FLAG", "HIDE", "PENDING_REVIEW" };

            if (!allowedActions.Contains(action))
            {
                errors[nameof(query.ModerationAction)] = new[] { "ModerationAction must be FLAG, HIDE, or PENDING_REVIEW." };
            }
        }

        if (query.PageNumber < 1)
        {
            errors[nameof(query.PageNumber)] = new[] { "PageNumber must be greater than or equal to 1." };
        }

        if (query.PageSize < 1 || query.PageSize > 100)
        {
            errors[nameof(query.PageSize)] = new[] { "PageSize must be between 1 and 100." };
        }

        if (query.PageNumber >= 1 && query.PageSize >= 1 && query.PageSize <= 100)
        {
            var skip = ((long)query.PageNumber - 1) * query.PageSize;

            if (skip > int.MaxValue)
            {
                errors[nameof(query.PageNumber)] = new[] { "PageNumber requested is too large." };
            }
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
