namespace CampusJob.Application.Features.AIModerationPolicies.DTOs;

public record AIModerationPolicyDto(
    long Id,
    string RuleName,
    string RuleScope,
    decimal ConfidenceThreshold,
    string ModerationAction,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc
);
