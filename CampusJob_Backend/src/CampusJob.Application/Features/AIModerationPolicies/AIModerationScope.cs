using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.AIModerationPolicies;

internal static class AIModerationScope
{
    // ALL applies to the two supported content types, including rules saved before this change.
    public static ModerationRuleRuleScope? Parse(string? scope) => scope?.Trim().ToUpperInvariant() switch
    {
        "JOB" => ModerationRuleRuleScope.Job,
        "POST" => ModerationRuleRuleScope.Post,
        "ALL" => ModerationRuleRuleScope.All,
        _ => null
    };
}
