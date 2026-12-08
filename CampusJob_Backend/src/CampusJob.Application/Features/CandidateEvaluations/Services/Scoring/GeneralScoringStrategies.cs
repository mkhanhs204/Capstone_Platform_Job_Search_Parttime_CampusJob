using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.CandidateEvaluations.Services.Scoring;

/// <summary>
/// Uses the AI score and applies the configured match threshold for general criteria.
/// </summary>
public sealed class GeneralCriterionScoringStrategy : ICandidateCriterionScoringStrategy
{
    public CandidateCriterionScoringRule Rule => CandidateCriterionScoringRule.General;

    public CandidateCriterionEvaluation Score(CandidateScoringContext context)
    {
        var evaluation = context.Evaluation;
        if (evaluation.MatchStatus == CriteriaMatchStatus.Unknown)
            return CandidateScoringHelpers.WithScore(evaluation, CriteriaMatchStatus.Unknown, 0m);

        if (evaluation.MatchPercentage is not decimal rawPercentage)
            return CandidateScoringHelpers.Unknown(evaluation, "AI chưa trả về điểm cho tiêu chí này.");

        var scored = CandidateScoringHelpers.WithScore(
            evaluation, evaluation.MatchStatus, Math.Clamp(rawPercentage, 0m, 100m));
        return scored with
        {
            MatchStatus = CandidateScoringRules.GetGeneralMatchStatus(
                scored.MatchStatus, scored.MatchPercentage, context.GeneralCriterionPassThreshold)
        };
    }
}

/// <summary>
/// Scores English proficiency criteria deterministically from an explicit IELTS band when present.
/// </summary>
public sealed class EnglishProficiencyScoringStrategy : ICandidateCriterionScoringStrategy
{
    public CandidateCriterionScoringRule Rule => CandidateCriterionScoringRule.EnglishProficiency;

    public CandidateCriterionEvaluation Score(CandidateScoringContext context)
    {
        var evaluation = context.Evaluation;
        if (evaluation.CandidateIeltsBand is decimal band && band is >= 0 and <= 9 && band % 0.5m == 0)
        {
            var percentage = evaluation.MatchStatus switch
            {
                CriteriaMatchStatus.Match => 60m + 40m * band / 9m,
                CriteriaMatchStatus.NoMatch => 59m * band / 9m,
                _ => 0m
            };

            return CandidateScoringHelpers.WithScore(evaluation, evaluation.MatchStatus, percentage);
        }

        return CandidateScoringHelpers.ScoreClampedByStatus(evaluation);
    }
}

/// <summary>
/// Scores general math criteria from an explicit 10-point national math exam score when present.
/// </summary>
public sealed class MathExamScoreScoringStrategy : ICandidateCriterionScoringStrategy
{
    public CandidateCriterionScoringRule Rule => CandidateCriterionScoringRule.MathExamScore;

    public CandidateCriterionEvaluation Score(CandidateScoringContext context)
    {
        var evaluation = context.Evaluation;
        var rawPercentage = evaluation.CandidateMathExamScore is >= 0 and <= 10
            ? evaluation.CandidateMathExamScore * 10m
            : null;

        return CandidateScoringHelpers.ScoreClampedByStatus(evaluation, rawPercentage);
    }
}
