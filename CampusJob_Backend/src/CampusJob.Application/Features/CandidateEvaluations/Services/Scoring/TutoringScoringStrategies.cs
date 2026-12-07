using System.Globalization;
using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.CandidateEvaluations.Services.Scoring;

/// <summary>
/// Scores the required high-school math exam threshold for math tutor jobs.
/// </summary>
public sealed class RequiredTutorMathScoringStrategy : ICandidateCriterionScoringStrategy
{
    private const decimal RequiredMathGrade = 8m;

    public CandidateCriterionScoringRule Rule => CandidateCriterionScoringRule.RequiredTutorMath;

    public CandidateCriterionEvaluation Score(CandidateScoringContext context)
    {
        var evaluation = context.Evaluation;
        if (evaluation.CandidateMathExamScore is not decimal grade || grade is < 0 or > 10)
            return CandidateScoringHelpers.Unknown(
                evaluation,
                "Cần xác minh điểm thi tốt nghiệp THPT môn Toán trên thang 10.");

        var score = grade.ToString("0.##", CultureInfo.GetCultureInfo("vi-VN"));
        var status = grade >= RequiredMathGrade
            ? CriteriaMatchStatus.Match
            : CriteriaMatchStatus.NoMatch;

        return CandidateScoringHelpers.WithScore(
            evaluation with
            {
                AiReason = $"Hồ sơ ghi điểm thi tốt nghiệp THPT môn Toán là {score}/10. Tiêu chí yêu cầu từ 8,0/10."
            },
            status,
            grade * 10m);
    }
}

/// <summary>
/// Scores whether the candidate has verifiable lower-secondary math tutoring experience.
/// </summary>
public sealed class LowerSecondaryTutoringScoringStrategy : ICandidateCriterionScoringStrategy
{
    private const decimal DetailedTutoringMonths = 6m;

    public CandidateCriterionScoringRule Rule => CandidateCriterionScoringRule.LowerSecondaryTutoring;

    public CandidateCriterionEvaluation Score(CandidateScoringContext context)
    {
        var evaluation = context.Evaluation;
        var evidence = evaluation.TutoringEvidence;

        return evidence?.HasLowerSecondaryTutoring switch
        {
            true => CandidateScoringHelpers.WithScore(
                evaluation,
                CriteriaMatchStatus.Match,
                evidence.LowerSecondaryTutoringMonths >= DetailedTutoringMonths
                    ? 100m
                    : CandidateScoringHelpers.BasicMatchPercentage),
            false => CandidateScoringHelpers.WithScore(evaluation, CriteriaMatchStatus.NoMatch, 0m),
            null => CandidateScoringHelpers.Unknown(
                evaluation,
                "Chưa đủ minh chứng đã từng kèm Toán cho học sinh THCS.")
        };
    }
}

/// <summary>
/// Scores tutoring methodology depth from extracted teaching method evidence.
/// </summary>
public sealed class TeachingMethodScoringStrategy : ICandidateCriterionScoringStrategy
{
    public CandidateCriterionScoringRule Rule => CandidateCriterionScoringRule.TeachingMethod;

    public CandidateCriterionEvaluation Score(CandidateScoringContext context)
    {
        var evaluation = context.Evaluation;
        return evaluation.TutoringEvidence?.HasDetailedTeachingMethod switch
        {
            true => CandidateScoringHelpers.WithScore(evaluation, CriteriaMatchStatus.Match, 100m),
            false => CandidateScoringHelpers.WithScore(
                evaluation,
                CriteriaMatchStatus.Match,
                CandidateScoringHelpers.BasicMatchPercentage),
            null when evaluation.MatchStatus == CriteriaMatchStatus.NoMatch =>
                CandidateScoringHelpers.WithScore(evaluation, CriteriaMatchStatus.NoMatch, 0m),
            null => CandidateScoringHelpers.Unknown(
                evaluation,
                "Chưa đủ minh chứng về phương pháp giảng dạy.")
        };
    }
}

/// <summary>
/// Scores candidate availability proportionally against configured teaching schedule days.
/// </summary>
public sealed class TeachingScheduleScoringStrategy : ICandidateCriterionScoringStrategy
{
    public CandidateCriterionScoringRule Rule => CandidateCriterionScoringRule.TeachingSchedule;

    public CandidateCriterionEvaluation Score(CandidateScoringContext context)
    {
        var evaluation = context.Evaluation;
        var schedule = context.TeachingSchedule;

        if (schedule is null || evaluation.TutoringEvidence?.AvailableTeachingIsoDays is not { } availableDays)
            return CandidateScoringHelpers.Unknown(
                evaluation,
                "Cần xác minh lịch rảnh trong các buổi dạy đã cấu hình.");

        var matchedDays = schedule.IsoDays.Count(availableDays.Contains);
        return CandidateScoringHelpers.WithScore(
            evaluation,
            matchedDays == schedule.IsoDays.Count ? CriteriaMatchStatus.Match : CriteriaMatchStatus.NoMatch,
            100m * matchedDays / schedule.IsoDays.Count);
    }
}

/// <summary>
/// Scores whether the candidate meets the minimum 3-month tutoring commitment.
/// </summary>
public sealed class TeachingCommitmentScoringStrategy : ICandidateCriterionScoringStrategy
{
    private const decimal RequiredTeachingMonths = 3m;

    public CandidateCriterionScoringRule Rule => CandidateCriterionScoringRule.TeachingCommitment;

    public CandidateCriterionEvaluation Score(CandidateScoringContext context)
    {
        var evaluation = context.Evaluation;
        var min = evaluation.TutoringEvidence?.MinimumCommitmentMonths;
        var max = evaluation.TutoringEvidence?.MaximumCommitmentMonths;

        if (min is < 0 || max is < 0 || min > max || (min is null && max is null))
            return CandidateScoringHelpers.Unknown(
                evaluation,
                "Cần xác minh thời gian ứng viên có thể cam kết dạy.");
        if (min >= RequiredTeachingMonths)
            return CandidateScoringHelpers.WithScore(evaluation, CriteriaMatchStatus.Match, 100m);
        if (max >= RequiredTeachingMonths)
            return CandidateScoringHelpers.WithScore(
                evaluation,
                CriteriaMatchStatus.Match,
                CandidateScoringHelpers.BasicMatchPercentage);
        if (max.HasValue)
            return CandidateScoringHelpers.WithScore(evaluation, CriteriaMatchStatus.NoMatch, 0m);

        return CandidateScoringHelpers.Unknown(
            evaluation,
            "Cần xác minh ứng viên có thể cam kết đủ 3 tháng.");
    }
}

/// <summary>
/// Enforces fixed recurring teaching schedule availability and minimum commitment duration.
/// </summary>
public sealed class FixedTeachingScheduleScoringStrategy : ICandidateCriterionScoringStrategy
{
    private static readonly Regex MinimumCommitmentPattern = new(
        @"\b(?:toi thieu|it nhat|tu)\s+([0-9]+(?:[.,][0-9]+)?)\s+thang\b",
        RegexOptions.CultureInvariant);

    public CandidateCriterionScoringRule Rule => CandidateCriterionScoringRule.FixedTeachingSchedule;

    public CandidateCriterionEvaluation Score(CandidateScoringContext context)
    {
        var evaluation = context.Evaluation;
        var schedule = context.TeachingSchedule;
        var evidence = evaluation.TutoringEvidence;
        var availableDays = evidence?.AvailableTeachingIsoDays;

        if (schedule is not null && availableDays is not null)
        {
            var matchedDays = schedule.IsoDays.Count(availableDays.Contains);
            if (matchedDays < schedule.IsoDays.Count)
            {
                return CandidateScoringHelpers.WithScore(
                    evaluation with
                    {
                        AiReason = $"Lịch rảnh khai báo phù hợp {matchedDays}/{schedule.IsoDays.Count} buổi mỗi tuần. " +
                            "Tiêu chí yêu cầu dạy đủ các buổi của ca cố định."
                    },
                    CriteriaMatchStatus.NoMatch,
                    0m);
            }
        }

        var duration = MinimumCommitmentPattern.Match(CandidateScoringHelpers.NormalizeText(context.Criterion.Value)).Groups[1].Value;
        if (decimal.TryParse(
                duration.Replace(',', '.'),
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var requiredMonths))
        {
            var minimum = evidence?.MinimumCommitmentMonths;
            var maximum = evidence?.MaximumCommitmentMonths;
            var validCommitment = minimum is not < 0 && maximum is not < 0 && !(minimum > maximum);
            var months = requiredMonths.ToString(CultureInfo.GetCultureInfo("vi-VN"));

            if (validCommitment && maximum < requiredMonths)
            {
                return CandidateScoringHelpers.WithScore(
                    evaluation with
                    {
                        AiReason = $"Thời gian ứng viên có thể dạy ngắn hơn mức tối thiểu {months} tháng."
                    },
                    CriteriaMatchStatus.NoMatch,
                    0m);
            }

            if (evaluation.MatchStatus == CriteriaMatchStatus.Match &&
                (!validCommitment || minimum is null || minimum < requiredMonths))
                return CandidateScoringHelpers.Unknown(
                    evaluation,
                    $"Cần xác minh ứng viên có thể cam kết dạy ít nhất {months} tháng.");
        }

        if (evaluation.MatchStatus == CriteriaMatchStatus.Match && schedule is not null && availableDays is null)
            return CandidateScoringHelpers.Unknown(
                evaluation,
                "Cần xác minh lịch rảnh theo từng buổi của ca dạy cố định.");

        return CandidateScoringHelpers.ScoreClampedByStatus(evaluation);
    }
}
