using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.CandidateEvaluations.Services;

public static class CandidateMatchPercentage
{
    public static decimal GetCriterionPercentage(ApplicationCriteriaResult result) =>
        result.MatchPercentage ?? (result.MatchStatus == CriteriaMatchStatus.Match ? 100m : 0m);

    public static decimal? Calculate(
        AiScreeningTaskStatus? screeningStatus,
        ICollection<JobCandidateCriterion> criteria,
        IReadOnlyDictionary<long, ApplicationCriteriaResult> resultsByCriterionId,
        CandidateScoringSettings? settings = null,
        IReadOnlyCollection<long>? generalCriterionIds = null)
    {
        if (screeningStatus != AiScreeningTaskStatus.Completed || criteria.Count == 0)
            return null;

        settings ??= CandidateScoringSettings.Default;
        if (settings.EnforceRequiredCriteria && HasRequiredFailure(
            criteria, resultsByCriterionId, generalCriterionIds, settings.GeneralCriterionPassThreshold))
            return 0m;

        decimal weightedTotal = 0;
        var totalWeight = 0;
        foreach (var criterion in criteria)
        {
            if (!resultsByCriterionId.TryGetValue(criterion.Id, out var result))
                return null;

            var weight = settings.GetWeight(criterion.IsRequired);
            weightedTotal += GetCriterionPercentage(result) * weight;
            totalWeight += weight;
        }

        return Math.Round(weightedTotal / totalWeight, 2, MidpointRounding.AwayFromZero);
    }

    public static string? GetRecommendation(
        AiScreeningTaskStatus? screeningStatus,
        decimal? matchPercentage,
        IEnumerable<JobCandidateCriterion> criteria,
        IReadOnlyDictionary<long, ApplicationCriteriaResult> resultsByCriterionId,
        CandidateScoringSettings? settings = null,
        IReadOnlyCollection<long>? generalCriterionIds = null)
    {
        if (screeningStatus != AiScreeningTaskStatus.Completed)
            return null;

        settings ??= CandidateScoringSettings.Default;
        if (settings.EnforceRequiredCriteria && HasRequiredFailure(
            criteria, resultsByCriterionId, generalCriterionIds, settings.GeneralCriterionPassThreshold))
            return "REQUIRED_CRITERIA_NOT_MET";

        if (criteria.Any(criterion => criterion.IsRequired &&
            resultsByCriterionId.GetValueOrDefault(criterion.Id)?.MatchStatus is not
                (CriteriaMatchStatus.Match or CriteriaMatchStatus.NoMatch)))
            return "NEEDS_VERIFICATION";

        if (!matchPercentage.HasValue)
            return null;

        return matchPercentage.Value >= settings.PriorityReviewThreshold ? "PRIORITY_REVIEW" : "REVIEW";
    }

    private static bool HasRequiredFailure(
        IEnumerable<JobCandidateCriterion> criteria,
        IReadOnlyDictionary<long, ApplicationCriteriaResult> resultsByCriterionId,
        IReadOnlyCollection<long>? generalCriterionIds,
        int generalCriterionPassThreshold) =>
        criteria.Any(criterion => criterion.IsRequired &&
            resultsByCriterionId.TryGetValue(criterion.Id, out var result) &&
            CandidateScoringRules.GetCriterionMatchStatus(
                result, generalCriterionIds?.Contains(criterion.Id) == true,
                generalCriterionPassThreshold) == CriteriaMatchStatus.NoMatch);
}
