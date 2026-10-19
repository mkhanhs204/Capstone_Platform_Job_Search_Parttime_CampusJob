using System.Text.Json.Serialization;

namespace CampusJob.API.Contracts.JobSeekers;

public sealed class AddPortfolioLinkRequest
{
    [JsonRequired]
    public required string Url { get; init; }

    public string? Caption { get; init; }
}
