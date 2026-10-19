using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class PackagePurchaseRepository : IPackagePurchaseRepository
{
    private readonly CampusJobDbContext _dbContext;

    public PackagePurchaseRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<RecruiterPackagePurchase?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.RecruiterPackagePurchases
            .Include(p => p.Package)
            .Include(p => p.Recruiter)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    public async Task<RecruiterPackagePurchase?> GetByOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default)
    {
        return await _dbContext.RecruiterPackagePurchases
            .Include(p => p.Package)
            .Include(p => p.Recruiter)
            .FirstOrDefaultAsync(p => p.OrderCode == orderCode, cancellationToken);
    }

    public async Task<IReadOnlyList<RecruiterPackagePurchase>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.RecruiterPackagePurchases
            .Include(p => p.Package)
            .Where(p => p.RecruiterId == recruiterId)
            .OrderByDescending(p => p.PurchasedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RecruiterPackagePurchase>> GetTransactionHistoryAsync(
        string recruiterId,
        CampusJob.Domain.Enums.PaymentStatus? status = null,
        DateTime? fromDateUtc = null,
        DateTime? toDateUtc = null,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.RecruiterPackagePurchases
            .Include(p => p.Package)
            .Where(p => p.RecruiterId == recruiterId);

        if (status.HasValue)
            query = query.Where(p => p.Status == status.Value);

        if (fromDateUtc.HasValue)
            query = query.Where(p => p.PurchasedAtUtc >= fromDateUtc.Value);

        if (toDateUtc.HasValue)
            query = query.Where(p => p.PurchasedAtUtc <= toDateUtc.Value);

        return await query
            .OrderByDescending(p => p.PurchasedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default)
    {
        return await _dbContext.RecruiterPackagePurchases
            .AnyAsync(p => p.OrderCode == orderCode, cancellationToken);
    }

    public async Task AddAsync(RecruiterPackagePurchase purchase, CancellationToken cancellationToken = default)
    {
        await _dbContext.RecruiterPackagePurchases.AddAsync(purchase, cancellationToken);
    }

    public Task UpdateAsync(RecruiterPackagePurchase purchase, CancellationToken cancellationToken = default)
    {
        _dbContext.RecruiterPackagePurchases.Update(purchase);
        return Task.CompletedTask;
    }
}
