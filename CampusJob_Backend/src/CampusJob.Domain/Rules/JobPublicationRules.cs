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

    // Recruitment expiry stops new offers. Existing shift offers retain their own
    // response window, even on hidden postings. Projects also require an open posting.
    public static string? ConfirmationBlock(Job job, DateTime nowUtc)
    {
        if (job.Status == JobStatus.Closed) return "JOB_CLOSED";
        if (job.ManagerModerationStatus == JobManagerModerationStatus.Rejected ||
            job.AiModerationStatus == JobAiModerationStatus.Rejected) return "JOB_REJECTED";
        if (job.JobType == JobType.ProjectDeadline &&
            (job.Status == JobStatus.Expired || job.ExpiredAtUtc <= nowUtc)) return "JOB_EXPIRED";
        return job.Status is JobStatus.Open or JobStatus.Expired ? null : "JOB_UNAVAILABLE";
    }
}
