using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Reviews;

/// <summary>
/// Centralized business rules governing candidate ratings, reviews, and reputation metrics.
/// </summary>
public static class CandidateReviewPolicy
{
    public const int SubmissionWindowDays = 14;
    public const int NoShowRollingWindowMonths = 12;
    public const int MinimumReviewsForAiScreening = 3;

    /// <summary>
    /// Reviews are enabled only for remote jobs or ProjectDeadline jobs (deliverable-based).
    /// Onsite shift-based jobs rely on objective completion/no-show metrics instead of public reviews.
    /// </summary>
    public static bool IsReviewEligible(JobType jobType, bool isRemote)
        => isRemote || jobType == JobType.ProjectDeadline;

    public static DateTime? GetSubmissionDeadlineUtc(DateTime? completedAtUtc)
        => completedAtUtc?.AddDays(SubmissionWindowDays);

    public static bool IsWithinSubmissionWindow(DateTime? completedAtUtc, DateTime nowUtc)
    {
        if (!completedAtUtc.HasValue)
            return true;

        return nowUtc <= completedAtUtc.Value.AddDays(SubmissionWindowDays);
    }

    public static bool CanSubmitReview(
        JobType jobType,
        bool isRemote,
        ApplicationStatus status,
        bool hasReview,
        DateTime? completedAtUtc,
        DateTime nowUtc)
        => IsReviewEligible(jobType, isRemote)
           && status == ApplicationStatus.Completed
           && !hasReview
           && IsWithinSubmissionWindow(completedAtUtc, nowUtc);

    public static DateTime GetNoShowRollingCutoffUtc(DateTime nowUtc)
        => nowUtc.AddMonths(-NoShowRollingWindowMonths);
}
