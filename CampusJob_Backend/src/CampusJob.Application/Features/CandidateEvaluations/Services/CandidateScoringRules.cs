using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.Applications;
using CampusJob.Application.Features.CandidateEvaluations.Services.Scoring;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;
using Rule = CampusJob.Application.Abstractions.ExternalServices.CandidateCriterionScoringRule;

namespace CampusJob.Application.Features.CandidateEvaluations.Services;

public static class CandidateScoringRules
{
    private static readonly Func<Job, IReadOnlyList<JobCandidateCriterion>, Rule[]?>[] MatchRubrics =
        [MathTutoringRubric.Match];

    public static IReadOnlyList<CandidateCriterionInput> BuildCriteria(Job job)
    {
        var criteria = job.JobCandidateCriteria.OrderBy(criterion => criterion.Id).ToArray();
        var rubric = MatchRubrics.Select(match => match(job, criteria)).FirstOrDefault(rules => rules is not null);

        return criteria.Select((criterion, index) => new CandidateCriterionInput(
            criterion.Id, criterion.CriterionName, criterion.CriterionValue, criterion.IsRequired,
            rubric?[index] ?? GetGeneralRule(criterion))).ToArray();
    }

    public static long[] GetGeneralCriterionIds(Job job) =>
        BuildCriteria(job)
            .Where(criterion => criterion.ScoringRule == Rule.General)
            .Select(criterion => criterion.Id)
            .ToArray();

    public static CriteriaMatchStatus GetCriterionMatchStatus(
        ApplicationCriteriaResult result, bool isGeneral, int threshold) =>
        isGeneral ? GetGeneralMatchStatus(result.MatchStatus, result.MatchPercentage, threshold) : result.MatchStatus;

    internal static CriteriaMatchStatus GetGeneralMatchStatus(
        CriteriaMatchStatus evidenceStatus, decimal? percentage, int threshold)
    {
        if (evidenceStatus is not (CriteriaMatchStatus.Match or CriteriaMatchStatus.NoMatch) ||
            percentage is not decimal score)
            return evidenceStatus;

        return score >= threshold ? CriteriaMatchStatus.Match : CriteriaMatchStatus.NoMatch;
    }

    public static CandidateTeachingSchedule? GetTeachingSchedule(
        JobApplication application, IReadOnlyList<CandidateCriterionInput> criteria)
    {
        var usesTutorSchedule = criteria.Any(criterion => criterion.ScoringRule == Rule.TeachingSchedule);
        if (!usesTutorSchedule && !criteria.Any(criterion => criterion.ScoringRule == Rule.FixedTeachingSchedule))
            return null;

        if (application.JobRecurringShift is not { } recurring)
            return usesTutorSchedule
                ? new CandidateTeachingSchedule([1, 3, 5], TimeSpan.FromHours(19), TimeSpan.FromHours(21))
                : null;

        var days = ApplicationWorkSchedule.GetRecurringDays(application);
        return days.Count > 0 ? new CandidateTeachingSchedule(days, recurring.StartTime, recurring.EndTime) : null;
    }

    private static Rule GetGeneralRule(JobCandidateCriterion criterion)
    {
        var name = CandidateScoringHelpers.NormalizeText(criterion.CriterionName);
        if (criterion.IsRequired && name.Contains("lich day co dinh"))
            return Rule.FixedTeachingSchedule;

        var description = CandidateScoringHelpers.NormalizeText(criterion.CriterionValue);
        if (name.Contains("toan"))
            return name.Contains("thpt") || description.Contains("thpt") ? Rule.MathExamScore : Rule.General;

        if (name.Contains("ielts") || name.Contains("tieng anh") || name.Contains("english") ||
            (description.Contains("ielts") && (name.Contains("ngoai ngu") || name.Contains("chung chi"))))
            return Rule.EnglishProficiency;

        return Rule.General;
    }
}
