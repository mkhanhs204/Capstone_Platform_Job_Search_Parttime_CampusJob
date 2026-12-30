using System.Text;
using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.Reviews;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.CandidateEvaluations.Services;

/// <summary>Judges the criteria the AI is not given the data for.</summary>
public static class PersonalCriterionEvaluator
{
    public const string RecruiterReason = "Hệ thống không chấm tự động tiêu chí này. Nhà tuyển dụng tự xem hồ sơ.";

    public static CandidateCriterionEvaluation Evaluate(
        long criterionId,
        CriterionPlan plan,
        DateOnly? dateOfBirth,
        string? address,
        (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)? reputation,
        DateOnly today)
    {
        CandidateCriterionEvaluation Result(CriteriaMatchStatus status, string reason) =>
            new(criterionId, status, reason, status == CriteriaMatchStatus.Match ? 100m : 0m);
        CandidateCriterionEvaluation Decide(bool met, string yes, string no) =>
            Result(met ? CriteriaMatchStatus.Match : CriteriaMatchStatus.NoMatch, met ? yes : no);

        switch (plan.Kind)
        {
            case PersonalCriterionKind.Age:
                if (dateOfBirth is not { } birth)
                    return Result(CriteriaMatchStatus.Unknown, "Hồ sơ chưa có ngày sinh.");
                var value = plan.ByBirthYear
                    ? birth.Year
                    : today.Year - birth.Year - (today < birth.AddYears(today.Year - birth.Year) ? 1 : 0);
                return Decide(
                    (plan.Minimum is null || value >= plan.Minimum) && (plan.Maximum is null || value <= plan.Maximum),
                    "Ngày sinh trên hồ sơ đáp ứng yêu cầu độ tuổi.",
                    "Ngày sinh trên hồ sơ không đáp ứng yêu cầu độ tuổi.");

            case PersonalCriterionKind.Area:
                // A different district does not prove the seeker is too far, so this never answers "no".
                return (plan.Places ?? []).Any(place => ContainsPlace(address, place))
                    ? Result(CriteriaMatchStatus.Match, "Địa chỉ trên hồ sơ thuộc khu vực yêu cầu.")
                    : Result(CriteriaMatchStatus.Unknown, "Chưa đủ căn cứ từ địa chỉ trên hồ sơ để kết luận khu vực.");

            case PersonalCriterionKind.NoShow:
                if (reputation is not { } history)
                    return Result(CriteriaMatchStatus.Unknown, "Chưa có dữ liệu lịch sử làm việc.");
                var window = CandidateReviewPolicy.NoShowRollingWindowMonths;
                var missed = $"Vắng ca {history.NoShowCount} lần trong {window} tháng gần nhất trên CampusJob.";
                return Decide(history.NoShowCount <= (plan.Maximum ?? 0), missed, missed);

            case PersonalCriterionKind.CompletedJobs:
                if (reputation is not { } done)
                    return Result(CriteriaMatchStatus.Unknown, "Chưa có dữ liệu lịch sử làm việc.");
                var finished = $"Đã hoàn thành {done.CompletedCount} công việc trên CampusJob, yêu cầu từ {plan.Minimum}.";
                return Decide(done.CompletedCount >= plan.Minimum, finished, finished);

            default:
                return Result(CriteriaMatchStatus.Unknown, RecruiterReason);
        }
    }

    private static bool ContainsPlace(string? address, string place) =>
        !string.IsNullOrWhiteSpace(address) && Regex.IsMatch(
            address.Normalize(NormalizationForm.FormC),
            $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(place)}(?![\p{{L}}\p{{N}}])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
}
