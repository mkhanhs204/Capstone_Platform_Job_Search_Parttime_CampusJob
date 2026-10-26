namespace CampusJob.Application.Features.AIModerationPolicies.Commands.CreateAIModerationPolicy;

public record CreateAIModerationPolicyCommand(
    string RuleName,
    string RuleScope,
    decimal? ConfidenceThreshold,
    string ModerationAction,
    bool IsActive = true
);
