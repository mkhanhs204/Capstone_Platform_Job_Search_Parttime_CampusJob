namespace CampusJob.Application.Features.AIModerationPolicies.Queries.GetAIModerationPolicies;

public record GetAIModerationPoliciesQuery(
    string? Search = null,
    string? Scope = null,
    bool? IsActive = null,
    int PageNumber = 1,
    int PageSize = 20,
    string? ModerationAction = null
);
