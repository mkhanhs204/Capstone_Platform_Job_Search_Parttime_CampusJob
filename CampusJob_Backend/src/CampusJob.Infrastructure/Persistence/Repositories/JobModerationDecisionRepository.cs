using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Events;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class JobModerationDecisionRepository : IJobModerationDecisionRepository
{
    private readonly CampusJobDbContext _context;

    public JobModerationDecisionRepository(CampusJobDbContext context)
    {
        _context = context;
    }

    public Task<Job?> GetJobWithRecruiterAndUserAsync(long jobId, CancellationToken cancellationToken = default) =>
        _context.Jobs
            .AsTracking()
            .Include(j => j.Recruiter)
                .ThenInclude(r => r.User)
            .Include(j => j.JobTimeSlots)
                .ThenInclude(s => s.Applications)
            .Include(j => j.RecurringShifts)
                .ThenInclude(r => r.Applications)
            .Include(j => j.Applications)
            .FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken);

    public Task<bool> HasAiWarningAsync(long jobId, CancellationToken cancellationToken = default) =>
        _context.Notifications.AnyAsync(n => n.SourceEventKey == AiModerationWarning.JobKey(jobId), cancellationToken);

    public Task<bool> HasQuotaRefundForJobAsync(long jobId, CancellationToken cancellationToken = default) =>
        _context.RecruiterQuotaLedgers
            .AsNoTracking()
            .AnyAsync(
                l => l.JobId == jobId
                    && l.Reason == RecruiterQuotaLedgerReason.JobRejectedRefund
                    && l.QuantityChange > 0,
                cancellationToken);

    public Task<RecruiterQuotaLedger?> GetLatestJobPostingDeductionAsync(
        long jobId,
        string recruiterId,
        CancellationToken cancellationToken = default) =>
        _context.RecruiterQuotaLedgers
            .AsNoTracking()
            .Where(l => l.JobId == jobId
                && l.RecruiterId == recruiterId
                && l.Reason == RecruiterQuotaLedgerReason.JobPosted
                && l.QuantityChange < 0)
            .OrderByDescending(l => l.CreatedAtUtc)
            .ThenByDescending(l => l.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<RecruiterQuota?> GetQuotaForUpdateAsync(string recruiterId, CancellationToken cancellationToken = default) =>
        _context.RecruiterQuotas
            .AsTracking()
            .FirstOrDefaultAsync(q => q.RecruiterId == recruiterId, cancellationToken);

    public async Task AddQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default)
    {
        await _context.RecruiterQuotas.AddAsync(quota, cancellationToken);
    }

    public async Task AddQuotaLedgerAsync(RecruiterQuotaLedger ledger, CancellationToken cancellationToken = default)
    {
        await _context.RecruiterQuotaLedgers.AddAsync(ledger, cancellationToken);
    }

    public async Task AddModerationActionAsync(ModerationAction action, CancellationToken cancellationToken = default)
    {
        await _context.ModerationActions.AddAsync(action, cancellationToken);
    }
}
