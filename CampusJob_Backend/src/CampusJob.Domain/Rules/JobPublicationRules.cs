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
        job.Status == JobStatus.Open
        && (!job.ExpiredAtUtc.HasValue || job.ExpiredAtUtc.Value > nowUtc)
        && job.ManagerModerationStatus != JobManagerModerationStatus.Rejected
        && job.AiModerationStatus != JobAiModerationStatus.Rejected;
}
