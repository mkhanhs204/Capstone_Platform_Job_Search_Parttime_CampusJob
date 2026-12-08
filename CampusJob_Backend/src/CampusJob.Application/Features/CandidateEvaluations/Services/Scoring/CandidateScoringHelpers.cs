using System.Globalization;
using System.Text;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.CandidateEvaluations.Services.Scoring;

internal static class CandidateScoringHelpers
{
    internal const decimal BasicMatchPercentage = 70m;

    public static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var letters = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        return string.Concat(letters.Where(character =>
                CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark))
            .Replace('đ', 'd');
    }

    public static CandidateCriterionEvaluation WithScore(
        CandidateCriterionEvaluation evaluation,
        CriteriaMatchStatus status,
        decimal percentage) =>
        evaluation with
        {
            MatchStatus = status,
            MatchPercentage = Math.Round(percentage, 2, MidpointRounding.AwayFromZero)
        };

    public static CandidateCriterionEvaluation Unknown(
        CandidateCriterionEvaluation evaluation,
        string reason) =>
        WithScore(evaluation with { AiReason = reason }, CriteriaMatchStatus.Unknown, 0m);

    public static CandidateCriterionEvaluation ScoreClampedByStatus(
        CandidateCriterionEvaluation evaluation,
        decimal? rawPercentage = null)
    {
        var sourcePercentage = rawPercentage ?? evaluation.MatchPercentage;
        var percentage = evaluation.MatchStatus switch
        {
            CriteriaMatchStatus.Match => Math.Clamp(sourcePercentage ?? 100m, 60m, 100m),
            CriteriaMatchStatus.NoMatch => Math.Clamp(sourcePercentage ?? 0m, 0m, 59m),
            _ => 0m
        };

        return WithScore(evaluation, evaluation.MatchStatus, percentage);
    }
}
