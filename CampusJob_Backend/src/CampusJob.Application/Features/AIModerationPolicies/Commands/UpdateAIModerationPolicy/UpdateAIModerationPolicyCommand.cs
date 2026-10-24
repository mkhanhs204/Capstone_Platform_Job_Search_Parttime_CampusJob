using System.Text.Json.Serialization;

namespace CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicy;

public record UpdateAIModerationPolicyCommand(
    string RuleName,
    string RuleScope,
    decimal? ConfidenceThreshold,
    string ModerationAction,
    bool? IsActive = null,
    [property: JsonIgnore] long Id = 0
);
