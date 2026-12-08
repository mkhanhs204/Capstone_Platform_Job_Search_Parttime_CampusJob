using CampusJob.Domain.Entities;
using Rule = CampusJob.Application.Abstractions.ExternalServices.CandidateCriterionScoringRule;

namespace CampusJob.Application.Features.CandidateEvaluations.Services.Scoring;

internal static class MathTutoringRubric
{
    public static Rule[]? Match(Job job, IReadOnlyList<JobCandidateCriterion> criteria)
    {
        var title = CandidateScoringHelpers.NormalizeText(job.Title);
        if (criteria.Count != 5 || !title.Contains("gia su") || !title.Contains("toan"))
            return null;

        var rules = criteria.Select(GetRule).ToArray();
        return !rules.Contains(Rule.General) && rules.Distinct().Count() == criteria.Count ? rules : null;
    }

    private static Rule GetRule(JobCandidateCriterion criterion) =>
        (CandidateScoringHelpers.NormalizeText(criterion.CriterionName), criterion.IsRequired) switch
        {
            ("toan" or "nen tang toan" or "nen tang kien thuc mon toan", true) => Rule.RequiredTutorMath,
            ("kinh nghiem thcs", true) => Rule.LowerSecondaryTutoring,
            ("phuong phap" or "phuong phap giang day", false) => Rule.TeachingMethod,
            ("lich" or "lich day" or "lich day khai trong cv", false) => Rule.TeachingSchedule,
            ("cam ket" or "thoi gian cam ket", false) => Rule.TeachingCommitment,
            _ => Rule.General
        };
}
