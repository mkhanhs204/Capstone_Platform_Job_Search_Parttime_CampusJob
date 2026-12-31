using CampusJob.Domain.Enums;

namespace CampusJob.Application.Abstractions.ExternalServices;

public sealed record CandidateCriterionInput(
    long Id,
    string Name,
    string Value,
    bool IsRequired,
    CandidateCriterionScoringRule ScoringRule = CandidateCriterionScoringRule.General);

public enum CandidateCriterionScoringRule
{
    General,
    EnglishProficiency,
    MathExamScore,
    RequiredTutorMath,
    LowerSecondaryTutoring,
    TeachingMethod,
    TeachingSchedule,
    TeachingCommitment,
    FixedTeachingSchedule
}

public sealed record CandidateTeachingSchedule(IReadOnlyList<int> IsoDays, TimeSpan StartTime, TimeSpan EndTime);

public sealed record CandidateTutoringEvidence(
    bool? HasLowerSecondaryTutoring,
    decimal? LowerSecondaryTutoringMonths,
    bool? HasDetailedTeachingMethod,
    IReadOnlyList<int>? AvailableTeachingIsoDays,
    decimal? MinimumCommitmentMonths,
    decimal? MaximumCommitmentMonths);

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
    CandidateTeachingSchedule? RequiredTeachingSchedule = null)
{
    /// <summary>How many personal values were removed, by kind. For logs; never sent to the AI.</summary>
    public IReadOnlyDictionary<string, int>? RedactionCounts { get; init; }
}

public sealed record CandidateCriterionEvaluation(
    long CriterionId,
    CriteriaMatchStatus MatchStatus,
    string AiReason,
    decimal? MatchPercentage = null,
    decimal? CandidateIeltsBand = null,
    decimal? CandidateMathExamScore = null,
    CandidateTutoringEvidence? TutoringEvidence = null);

public interface ICandidateEvaluationClient
{
    Task<IReadOnlyList<CandidateCriterionEvaluation>> EvaluateAsync(
        CandidateEvaluationInput input,
        CancellationToken cancellationToken = default);
}
