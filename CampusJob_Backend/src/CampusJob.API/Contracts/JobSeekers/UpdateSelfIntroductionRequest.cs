using System.Text.Json.Serialization;

namespace CampusJob.API.Contracts.JobSeekers;

public sealed class UpdateSelfIntroductionRequest
{
    [JsonRequired]
    public required string? SelfIntroduction { get; init; }
}
