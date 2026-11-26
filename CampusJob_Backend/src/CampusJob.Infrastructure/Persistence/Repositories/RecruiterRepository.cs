using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Models;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class RecruiterRepository : IRecruiterRepository
{
    private readonly CampusJobDbContext _dbContext;

    public RecruiterRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Recruiter?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Recruiters
            .Include(r => r.RecruiterQuota)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    public async Task<Recruiter?> GetByIdWithUserAsync(string id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Recruiters
            .Include(r => r.User)
            .Include(r => r.RecruiterQuota)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    public async Task<bool> ExistsAsync(string id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Recruiters.AnyAsync(r => r.Id == id, cancellationToken);
    }

    public async Task<bool> IsCitizenIdHashUsedByAnotherRecruiterAsync(
        string citizenIdHash,
        string currentRecruiterId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Recruiters.AnyAsync(
            r => r.CitizenIdHash == citizenIdHash && r.Id != currentRecruiterId,
            cancellationToken);
    }

    public async Task AddAsync(Recruiter recruiter, CancellationToken cancellationToken = default)
    {
        await _dbContext.Recruiters.AddAsync(recruiter, cancellationToken);
    }

    public Task UpdateAsync(Recruiter recruiter, CancellationToken cancellationToken = default)
    {
        _dbContext.Recruiters.Update(recruiter);
        return Task.CompletedTask;
    }

    public async Task<RecruiterQuota?> GetQuotaByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.RecruiterQuotas
            .FirstOrDefaultAsync(q => q.RecruiterId == recruiterId, cancellationToken);
    }

    public async Task AddQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default)
    {
        await _dbContext.RecruiterQuotas.AddAsync(quota, cancellationToken);
    }

    public Task UpdateQuotaAsync(RecruiterQuota quota, CancellationToken cancellationToken = default)
    {
        _dbContext.RecruiterQuotas.Update(quota);
        return Task.CompletedTask;
    }

    public async Task AddQuotaLedgerAsync(RecruiterQuotaLedger ledger, CancellationToken cancellationToken = default)
    {
        await _dbContext.RecruiterQuotaLedgers.AddAsync(ledger, cancellationToken);
    }

    public async Task<IReadOnlyList<RecruiterQuotaLedger>> GetQuotaLedgersByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.RecruiterQuotaLedgers
            .Where(l => l.RecruiterId == recruiterId)
            .OrderByDescending(l => l.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<PaginatedResult<RecruiterQuotaLedger>> GetQuotaLedgersByRecruiterIdAsync(
        string recruiterId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.RecruiterQuotaLedgers
            .Where(l => l.RecruiterId == recruiterId);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(l => l.CreatedAtUtc)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PaginatedResult<RecruiterQuotaLedger>(items, total, pageNumber, pageSize);
    }

    public async Task<PaymentEvent?> GetPaymentEventByProviderIdAsync(string providerEventId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.PaymentEvents
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.ProviderEventId == providerEventId, cancellationToken);
    }

    public async Task AddPaymentEventAsync(PaymentEvent paymentEvent, CancellationToken cancellationToken = default)
    {
        await _dbContext.PaymentEvents.AddAsync(paymentEvent, cancellationToken);
    }
}
