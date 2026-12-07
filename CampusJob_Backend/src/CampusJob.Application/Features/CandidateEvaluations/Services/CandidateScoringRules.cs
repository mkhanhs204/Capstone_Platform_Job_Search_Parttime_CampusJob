using System.Globalization;
using System.Text;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.Applications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using JobApplication = CampusJob.Domain.Entities.Application;
using Rule = CampusJob.Application.Abstractions.ExternalServices.CandidateCriterionScoringRule;

namespace CampusJob.Application.Features.CandidateEvaluations.Services;

internal static class CandidateScoringRules
{
    internal const decimal RequiredTutorMathGrade = 8m;
    internal const decimal DetailedTutoringMonths = 6m;
    internal const decimal RequiredTeachingMonths = 3m;
    private const decimal BasicMatchPercentage = 70m;

    public static IReadOnlyList<CandidateCriterionInput> BuildCriteria(Job job)
    {
        var criteria = job.JobCandidateCriteria.OrderBy(criterion => criterion.Id).ToArray();
        var tutorRules = criteria.Select(GetTutorRule).ToArray();
        var title = Normalize(job.Title);
        // The template uses two required criteria and three preferred criteria.
        var usesTutorRubric = title.Contains("gia su") && title.Contains("toan") &&
            tutorRules.Length == 5 && tutorRules.Distinct().Count() == 5 && !tutorRules.Contains(Rule.General);

        return criteria.Select((criterion, index) => new CandidateCriterionInput(
            criterion.Id, criterion.CriterionName, criterion.CriterionValue, criterion.IsRequired,
            usesTutorRubric ? tutorRules[index] : GetGeneralRule(criterion))).ToArray();
    }

    public static CandidateTeachingSchedule? GetTeachingSchedule(
        JobApplication application, IReadOnlyList<CandidateCriterionInput> criteria)
    {
        if (!criteria.Any(criterion => criterion.ScoringRule == Rule.TeachingSchedule))
            return null;

        if (application.JobRecurringShift is not { } recurring)
            return new CandidateTeachingSchedule([1, 3, 5], TimeSpan.FromHours(19), TimeSpan.FromHours(21));

        var days = ApplicationWorkSchedule.GetRecurringDays(application);
        return days.Count > 0 ? new CandidateTeachingSchedule(days, recurring.StartTime, recurring.EndTime) : null;
    }

    public static CandidateCriterionEvaluation Score(
        CandidateCriterionInput criterion,
        CandidateCriterionEvaluation evaluation,
        CandidateTeachingSchedule? teachingSchedule)
    {
        var evidence = evaluation.TutoringEvidence;
        return criterion.ScoringRule switch
        {
            Rule.RequiredTutorMath => ScoreRequiredTutorMath(evaluation),
            Rule.LowerSecondaryTutoring => evidence?.HasLowerSecondaryTutoring switch
            {
                true => WithScore(evaluation, CriteriaMatchStatus.Match,
                    evidence?.LowerSecondaryTutoringMonths >= DetailedTutoringMonths ? 100m : BasicMatchPercentage),
                false => WithScore(evaluation, CriteriaMatchStatus.NoMatch, 0m),
                null => Unknown(evaluation, "Chưa đủ minh chứng đã từng kèm Toán cho học sinh THCS.")
            },
            Rule.TeachingMethod => evidence?.HasDetailedTeachingMethod switch
            {
                true => WithScore(evaluation, CriteriaMatchStatus.Match, 100m),
                false => WithScore(evaluation, CriteriaMatchStatus.Match, BasicMatchPercentage),
                null when evaluation.MatchStatus == CriteriaMatchStatus.NoMatch =>
                    WithScore(evaluation, CriteriaMatchStatus.NoMatch, 0m),
                null => Unknown(evaluation, "Chưa đủ minh chứng về phương pháp giảng dạy.")
            },
            Rule.TeachingSchedule => ScoreTeachingSchedule(evaluation, teachingSchedule),
            Rule.TeachingCommitment => ScoreTeachingCommitment(evaluation),
            _ => ScoreGeneralCriterion(criterion.ScoringRule, evaluation)
        };
    }

    private static CandidateCriterionEvaluation ScoreRequiredTutorMath(CandidateCriterionEvaluation evaluation)
    {
        if (evaluation.CandidateMathExamScore is not decimal grade || grade is < 0 or > 10)
            return Unknown(evaluation, "Cần xác minh điểm thi tốt nghiệp THPT môn Toán trên thang 10.");

        var score = grade.ToString("0.##", CultureInfo.GetCultureInfo("vi-VN"));
        var status = grade >= RequiredTutorMathGrade ? CriteriaMatchStatus.Match : CriteriaMatchStatus.NoMatch;
        return WithScore(evaluation with
        {
            AiReason = $"Hồ sơ ghi điểm thi tốt nghiệp THPT môn Toán là {score}/10. Tiêu chí yêu cầu từ 8,0/10."
        }, status, grade * 10m);
    }

    private static CandidateCriterionEvaluation ScoreGeneralCriterion(Rule rule, CandidateCriterionEvaluation evaluation)
    {
        var rawPercentage = rule == Rule.MathExamScore && evaluation.CandidateMathExamScore is >= 0 and <= 10
            ? evaluation.CandidateMathExamScore * 10m
            : evaluation.MatchPercentage;
        var percentage = evaluation.MatchStatus switch
        {
            CriteriaMatchStatus.Match => Math.Clamp(rawPercentage ?? 100m, 60m, 100m),
            CriteriaMatchStatus.NoMatch => Math.Clamp(rawPercentage ?? 0m, 0m, 59m),
            _ => 0m
        };

        if (rule == Rule.EnglishProficiency &&
            evaluation.CandidateIeltsBand is decimal band && band is >= 0 and <= 9 && band % 0.5m == 0)
        {
            percentage = evaluation.MatchStatus switch
            {
                CriteriaMatchStatus.Match => 60m + 40m * band / 9m,
                CriteriaMatchStatus.NoMatch => 59m * band / 9m,
                _ => 0m
            };
        }

        return WithScore(evaluation, evaluation.MatchStatus, percentage);
    }

    private static CandidateCriterionEvaluation ScoreTeachingSchedule(
        CandidateCriterionEvaluation evaluation, CandidateTeachingSchedule? schedule)
    {
        if (schedule is null || evaluation.TutoringEvidence?.AvailableTeachingIsoDays is not { } availableDays)
            return Unknown(evaluation, "Cần xác minh lịch rảnh trong các buổi dạy đã cấu hình.");

        var matchedDays = schedule.IsoDays.Count(availableDays.Contains);
        return WithScore(evaluation,
            matchedDays == schedule.IsoDays.Count ? CriteriaMatchStatus.Match : CriteriaMatchStatus.NoMatch,
            100m * matchedDays / schedule.IsoDays.Count);
    }

    private static CandidateCriterionEvaluation ScoreTeachingCommitment(CandidateCriterionEvaluation evaluation)
    {
        var min = evaluation.TutoringEvidence?.MinimumCommitmentMonths;
        var max = evaluation.TutoringEvidence?.MaximumCommitmentMonths;
        if (min is < 0 || max is < 0 || min > max || (min is null && max is null))
            return Unknown(evaluation, "Cần xác minh thời gian ứng viên có thể cam kết dạy.");
        if (min >= RequiredTeachingMonths)
            return WithScore(evaluation, CriteriaMatchStatus.Match, 100m);
        if (max >= RequiredTeachingMonths)
            return WithScore(evaluation, CriteriaMatchStatus.Match, BasicMatchPercentage);
        if (max.HasValue)
            return WithScore(evaluation, CriteriaMatchStatus.NoMatch, 0m);
        return Unknown(evaluation, "Cần xác minh ứng viên có thể cam kết đủ 3 tháng.");
    }

    private static CandidateCriterionEvaluation WithScore(
        CandidateCriterionEvaluation evaluation, CriteriaMatchStatus status, decimal percentage) =>
        evaluation with
        {
            MatchStatus = status,
            MatchPercentage = Math.Round(percentage, 2, MidpointRounding.AwayFromZero)
        };

    private static CandidateCriterionEvaluation Unknown(CandidateCriterionEvaluation evaluation, string reason) =>
        WithScore(evaluation with { AiReason = reason }, CriteriaMatchStatus.Unknown, 0m);

    private static Rule GetTutorRule(JobCandidateCriterion criterion) =>
        (Normalize(criterion.CriterionName), criterion.IsRequired) switch
        {
            ("toan" or "nen tang toan" or "nen tang kien thuc mon toan", true) => Rule.RequiredTutorMath,
            ("kinh nghiem thcs", true) => Rule.LowerSecondaryTutoring,
            ("phuong phap" or "phuong phap giang day", false) => Rule.TeachingMethod,
            ("lich" or "lich day" or "lich day khai trong cv", false) => Rule.TeachingSchedule,
            ("cam ket" or "thoi gian cam ket", false) => Rule.TeachingCommitment,
            _ => Rule.General
        };

    private static Rule GetGeneralRule(JobCandidateCriterion criterion)
    {
        var name = Normalize(criterion.CriterionName);
        var description = Normalize(criterion.CriterionValue);
        if (name.Contains("toan"))
            return name.Contains("thpt") || description.Contains("thpt") ? Rule.MathExamScore : Rule.General;

        if (name.Contains("ielts") || name.Contains("tieng anh") || name.Contains("english") ||
            (description.Contains("ielts") && (name.Contains("ngoai ngu") || name.Contains("chung chi"))))
            return Rule.EnglishProficiency;

        return Rule.General;
    }

    private static string Normalize(string value)
    {
        var letters = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        return string.Concat(letters.Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark))
            .Replace('đ', 'd');
    }
}
