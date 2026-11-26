using CampusJob.Application.Abstractions.ExternalServices;

namespace CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;

public sealed record AnalyzeJobCriterionInput(
    string CriterionName,
    string CriterionValue,
    bool IsRequired);

public sealed class AnalyzeJobCommand
{
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string? Requirements { get; init; }
    public string Address { get; init; } = string.Empty;
    public decimal? Salary { get; init; }
    public string? CoverImageUrl { get; init; }
    public IReadOnlyList<AiModerationImage>? Images { get; init; }
    public IReadOnlyList<AnalyzeJobCriterionInput> CandidateCriteria { get; init; } = [];
}
