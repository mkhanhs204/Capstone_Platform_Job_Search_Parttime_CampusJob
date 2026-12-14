using System.Linq.Expressions;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Rules;

public static class JobPublicationRules
{
    public static Expression<Func<Job, bool>> ModerationApproved { get; } = job =>
        (job.AiModerationStatus == JobAiModerationStatus.Approved
            && (job.ManagerModerationStatus == JobManagerModerationStatus.NotRequired
                || job.ManagerModerationStatus == JobManagerModerationStatus.Approved))
        || (job.AiModerationStatus == JobAiModerationStatus.Flagged
            && job.ManagerModerationStatus == JobManagerModerationStatus.Approved);

    private static readonly Func<Job, bool> HasModerationApproval = ModerationApproved.Compile();

    public static bool IsPublic(Job job, DateTime nowUtc) =>
        job.Status == JobStatus.Open
        && !job.IsHidden
        && (!job.ExpiredAtUtc.HasValue || job.ExpiredAtUtc.Value > nowUtc)
        && HasModerationApproval(job);

    public static bool CanSendOffer(Job job, DateTime nowUtc) =>
        job.Status == JobStatus.Open
        && (!job.ExpiredAtUtc.HasValue || job.ExpiredAtUtc.Value > nowUtc)
        && HasModerationApproval(job);

    public static bool CanConfirmOffer(Job job, DateTime nowUtc) =>
        ConfirmationBlock(job, nowUtc) is null;

    // An existing applicant may accept on a hidden posting. Public discovery has stricter rules.
    public static string? ConfirmationBlock(Job job, DateTime nowUtc)
    {
        if (job.Status == JobStatus.Closed) return "JOB_CLOSED";
        if (job.Status == JobStatus.Expired || job.ExpiredAtUtc <= nowUtc) return "JOB_EXPIRED";
        if (job.ManagerModerationStatus == JobManagerModerationStatus.Rejected ||
            job.AiModerationStatus == JobAiModerationStatus.Rejected) return "JOB_REJECTED";
        return job.Status == JobStatus.Open ? null : "JOB_UNAVAILABLE";
    }
}
