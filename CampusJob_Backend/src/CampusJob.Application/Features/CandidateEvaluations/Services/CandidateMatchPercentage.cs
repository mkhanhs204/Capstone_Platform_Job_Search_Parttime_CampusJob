using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.CandidateEvaluations.Services;

public static class CandidateMatchPercentage
{
    public const int RequiredWeight = 2;
    public const int PreferredWeight = 1;
    public const decimal PriorityReviewThreshold = 70m;

    public static int GetWeight(bool isRequired) => isRequired ? RequiredWeight : PreferredWeight;

    public static decimal GetCriterionPercentage(ApplicationCriteriaResult result) =>
        result.MatchPercentage ?? (result.MatchStatus == CriteriaMatchStatus.Match ? 100m : 0m);

    public static decimal? Calculate(
        AiScreeningTaskStatus? screeningStatus,
        ICollection<JobCandidateCriterion> criteria,
        IReadOnlyDictionary<long, ApplicationCriteriaResult> resultsByCriterionId)
    {
        if (screeningStatus != AiScreeningTaskStatus.Completed || criteria.Count == 0)
            return null;

        decimal weightedTotal = 0;
        var totalWeight = 0;
        foreach (var criterion in criteria)
        {
            if (!resultsByCriterionId.TryGetValue(criterion.Id, out var result))
                return null;

            var weight = GetWeight(criterion.IsRequired);
            weightedTotal += GetCriterionPercentage(result) * weight;
            totalWeight += weight;
        }

        return Math.Round(weightedTotal / totalWeight, 2, MidpointRounding.AwayFromZero);
    }

    public static string? GetRecommendation(
        decimal? matchPercentage,
        IEnumerable<JobCandidateCriterion> criteria,
        IReadOnlyDictionary<long, ApplicationCriteriaResult> resultsByCriterionId)
    {
        if (!matchPercentage.HasValue)
            return null;

        var requiredStatuses = criteria
            .Where(criterion => criterion.IsRequired)
            .Select(criterion => resultsByCriterionId.GetValueOrDefault(criterion.Id)?.MatchStatus)
            .ToArray();

        if (requiredStatuses.Contains(CriteriaMatchStatus.NoMatch))
            return "REQUIRED_CRITERIA_NOT_MET";

        if (requiredStatuses.Any(status => status != CriteriaMatchStatus.Match))
            return "NEEDS_VERIFICATION";

        return matchPercentage.Value >= PriorityReviewThreshold ? "PRIORITY_REVIEW" : "REVIEW";
    }
}
