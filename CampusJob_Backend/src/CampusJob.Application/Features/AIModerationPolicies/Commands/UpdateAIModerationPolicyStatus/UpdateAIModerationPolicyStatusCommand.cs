using System.Text.Json.Serialization;

namespace CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicyStatus;

public record UpdateAIModerationPolicyStatusCommand(
    bool? IsActive,
    [property: JsonIgnore] long Id = 0
);
