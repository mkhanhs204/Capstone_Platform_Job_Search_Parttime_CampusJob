using System.Text.Json.Serialization;

namespace CampusJob.API.Contracts.JobSeekers;

public sealed class ReorderPortfolioMediaRequest
{
    [JsonRequired]
    public required IReadOnlyList<long> OrderedMediaIds { get; init; }
}
