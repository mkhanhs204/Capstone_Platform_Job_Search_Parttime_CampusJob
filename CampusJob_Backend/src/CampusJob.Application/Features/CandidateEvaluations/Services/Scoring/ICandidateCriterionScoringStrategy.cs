using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.CandidateEvaluations.Services.Scoring;

/// <summary>
/// Input context passed to a criterion scoring strategy.
/// </summary>
public sealed record CandidateScoringContext(
    CandidateCriterionInput Criterion,
    CandidateCriterionEvaluation Evaluation,
    CandidateTeachingSchedule? TeachingSchedule,
    int GeneralCriterionPassThreshold = CandidateScoringSettings.DefaultGeneralCriterionPassThreshold);

/// <summary>
/// Evaluates and normalizes the score for a single <see cref="CandidateCriterionScoringRule"/>.
/// </summary>
public interface ICandidateCriterionScoringStrategy
{
    CandidateCriterionScoringRule Rule { get; }

    CandidateCriterionEvaluation Score(CandidateScoringContext context);
}

/// <summary>
/// Dispatches candidate criterion scoring to the registered strategy for each criterion's rule.
/// </summary>
public interface ICandidateCriterionScorer
{
    CandidateCriterionEvaluation Score(
        CandidateCriterionInput criterion,
        CandidateCriterionEvaluation evaluation,
        CandidateTeachingSchedule? teachingSchedule,
        int generalCriterionPassThreshold = CandidateScoringSettings.DefaultGeneralCriterionPassThreshold);
}
