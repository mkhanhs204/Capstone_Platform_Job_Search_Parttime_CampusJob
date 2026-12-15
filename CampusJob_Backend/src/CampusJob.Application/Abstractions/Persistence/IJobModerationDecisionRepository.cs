using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IJobModerationDecisionRepository
{
    Task<Job?> GetJobWithRecruiterAndUserAsync(long jobId, CancellationToken cancellationToken = default);
    Task<bool> HasQuotaRefundForJobAsync(long jobId, CancellationToken cancellationToken = default);
    Task<bool> HasAiWarningAsync(long jobId, CancellationToken cancellationToken = default);
    Task<RecruiterQuotaLedger?> GetLatestJobPostingDeductionAsync(long jobId, string recruiterId, CancellationToken cancellationToken = default);
    Task<RecruiterQuota?> GetQuotaForUpdateAsync(string recruiterId, CancellationToken cancellationToken = default);
    Task AddQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default);
    Task AddQuotaLedgerAsync(RecruiterQuotaLedger ledger, CancellationToken cancellationToken = default);
    Task AddModerationActionAsync(ModerationAction action, CancellationToken cancellationToken = default);
}
