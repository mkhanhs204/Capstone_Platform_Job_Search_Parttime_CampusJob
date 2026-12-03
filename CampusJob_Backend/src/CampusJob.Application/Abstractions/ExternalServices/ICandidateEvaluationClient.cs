using CampusJob.Domain.Enums;

namespace CampusJob.Application.Abstractions.ExternalServices;

public sealed record CandidateCriterionInput(
    long Id,
    string Name,
    string Value,
    bool IsRequired);

public sealed record CandidateTextSource(
    string SourceId,
    string Text);

public sealed record CandidateDocument(
    string SourceId,
    string MimeType,
    byte[] Content);

public sealed record CandidateEvaluationInput(
    string JobTitle,
    string JobDescription,
    IReadOnlyList<CandidateCriterionInput> Criteria,
    IReadOnlyList<CandidateTextSource> TextSources,
    IReadOnlyList<CandidateDocument> Documents);

public sealed record CandidateCriterionEvaluation(
    long CriterionId,
    CriteriaMatchStatus MatchStatus,
    string AiReason,
    decimal? MatchPercentage = null,
    decimal? CandidateIeltsBand = null);

public interface ICandidateEvaluationClient
{
    Task<IReadOnlyList<CandidateCriterionEvaluation>> EvaluateAsync(
        CandidateEvaluationInput input,
        CancellationToken cancellationToken = default);
}
