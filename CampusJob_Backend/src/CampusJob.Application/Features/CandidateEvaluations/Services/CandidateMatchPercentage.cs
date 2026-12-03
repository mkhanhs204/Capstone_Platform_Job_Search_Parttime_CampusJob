using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.CandidateEvaluations.Services;

public static class CandidateMatchPercentage
{
    public static decimal? Calculate(
        AiScreeningTaskStatus? screeningStatus,
        ICollection<JobCandidateCriterion> criteria,
        IReadOnlyDictionary<long, ApplicationCriteriaResult> resultsByCriterionId)
    {
        if (screeningStatus != AiScreeningTaskStatus.Completed || criteria.Count == 0)
            return null;

        decimal total = 0;
        foreach (var criterion in criteria)
        {
            if (!resultsByCriterionId.TryGetValue(criterion.Id, out var result))
                return null;

            total += result.MatchPercentage ?? (result.MatchStatus == CriteriaMatchStatus.Match ? 100m : 0m);
        }

        return Math.Round(total / criteria.Count, 2, MidpointRounding.AwayFromZero);
    }
}
