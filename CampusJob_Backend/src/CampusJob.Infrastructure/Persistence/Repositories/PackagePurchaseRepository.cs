using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Payments.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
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
                .ThenInclude(r => r.User)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    public async Task<RecruiterPackagePurchase?> GetByOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default)
    {
        return await _dbContext.RecruiterPackagePurchases
            .Include(p => p.Package)
            .Include(p => p.Recruiter)
                .ThenInclude(r => r.User)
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

    public async Task<PaginatedResult<RecruiterPackagePurchase>> GetByRecruiterIdAsync(
        string recruiterId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.RecruiterPackagePurchases
            .Include(p => p.Package)
            .Where(p => p.RecruiterId == recruiterId);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(p => p.PurchasedAtUtc)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PaginatedResult<RecruiterPackagePurchase>(items, total, pageNumber, pageSize);
    }

    public async Task<IReadOnlyList<RecruiterPackagePurchase>> GetTransactionHistoryAsync(
        string recruiterId,
        PaymentStatus? status = null,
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

    public async Task<PaginatedResult<RecruiterPackagePurchase>> GetTransactionHistoryAsync(
        string recruiterId,
        PaymentStatus? status,
        DateTime? fromDateUtc,
        DateTime? toDateUtc,
        int pageNumber,
        int pageSize,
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

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(p => p.PurchasedAtUtc)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PaginatedResult<RecruiterPackagePurchase>(items, total, pageNumber, pageSize);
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

    public async Task<IReadOnlyList<RecruiterPackagePurchase>> GetPendingPurchasesAsync(
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.RecruiterPackagePurchases
            .Include(p => p.Package)
            .Include(p => p.Recruiter)
                .ThenInclude(r => r.User)
            .Where(p => p.Status == PaymentStatus.Pending)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RecruiterPackagePurchase>> GetExpiredPendingPurchasesAsync(
        DateTime cutoffUtc,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.RecruiterPackagePurchases
            .Where(p => p.Status == PaymentStatus.Pending && p.PurchasedAtUtc <= cutoffUtc)
            .ToListAsync(cancellationToken);
    }

    private IQueryable<RecruiterPackagePurchase> BuildFilteredQuery(
        string? search,
        string? recruiterId,
        PaymentStatus? status,
        DateTime? fromDateUtc,
        DateTime? toDateUtc)
    {
        var query = _dbContext.RecruiterPackagePurchases
            .AsNoTracking()
            .Include(p => p.Package)
            .Include(p => p.Recruiter)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(recruiterId))
        {
            var rid = recruiterId.Trim();
            query = query.Where(p => p.RecruiterId == rid);
        }

        if (status.HasValue)
        {
            query = query.Where(p => p.Status == status.Value);
        }

        if (fromDateUtc.HasValue)
        {
            query = query.Where(p => p.PurchasedAtUtc >= fromDateUtc.Value);
        }

        if (toDateUtc.HasValue)
        {
            query = query.Where(p => p.PurchasedAtUtc <= toDateUtc.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim();
            query = query.Where(p =>
                p.OrderCode.ToString().Contains(keyword) ||
                (p.Package != null && p.Package.Name.Contains(keyword)) ||
                (p.Recruiter != null && p.Recruiter.CompanyName.Contains(keyword)) ||
                p.RecruiterId.Contains(keyword)
            );
        }

        return query;
    }

    public async Task<PaginatedResult<ManagerTransactionItemDto>> GetManagerTransactionsAsync(
        string? search,
        string? recruiterId,
        PaymentStatus? status,
        DateTime? fromDateUtc,
        DateTime? toDateUtc,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = BuildFilteredQuery(search, recruiterId, status, fromDateUtc, toDateUtc);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(p => p.PurchasedAtUtc)
            .ThenByDescending(p => p.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new ManagerTransactionItemDto(
                p.Id,
                p.OrderCode,
                p.RecruiterId,
                p.Recruiter != null ? p.Recruiter.CompanyName : string.Empty,
                p.PackageId,
                p.Package != null ? p.Package.Name : string.Empty,
                p.PricePaid,
                p.Status.ToString().ToUpperInvariant(),
                p.Package != null ? p.Package.NormalPostLimit : null,
                p.Package != null ? p.Package.UrgentPostLimit : null,
                p.PurchasedAtUtc
            ))
            .ToListAsync(cancellationToken);

        return new PaginatedResult<ManagerTransactionItemDto>(
            items,
            totalCount,
            pageNumber,
            pageSize
        );
    }

    public async Task<TransactionSummaryDto> GetTransactionSummaryAsync(
        string? search,
        string? recruiterId,
        PaymentStatus? status,
        DateTime? fromDateUtc,
        DateTime? toDateUtc,
        CancellationToken cancellationToken = default)
    {
        var query = BuildFilteredQuery(search, recruiterId, status, fromDateUtc, toDateUtc);

        var totalCount = await query.CountAsync(cancellationToken);
        var paidCount = await query.CountAsync(p => p.Status == PaymentStatus.Paid, cancellationToken);
        var pendingCount = await query.CountAsync(p => p.Status == PaymentStatus.Pending, cancellationToken);
        var cancelledCount = await query.CountAsync(p => p.Status == PaymentStatus.Cancelled, cancellationToken);
        var totalRevenue = await query
            .Where(p => p.Status == PaymentStatus.Paid)
            .SumAsync(p => p.PricePaid, cancellationToken);

        return new TransactionSummaryDto(
            totalRevenue,
            paidCount,
            pendingCount,
            cancelledCount,
            totalCount
        );
    }

    public async Task<IReadOnlyList<ManagerTransactionItemDto>> GetAllFilteredTransactionsAsync(
        string? search,
        string? recruiterId,
        PaymentStatus? status,
        DateTime? fromDateUtc,
        DateTime? toDateUtc,
        CancellationToken cancellationToken = default)
    {
        var query = BuildFilteredQuery(search, recruiterId, status, fromDateUtc, toDateUtc);

        return await query
            .OrderByDescending(p => p.PurchasedAtUtc)
            .ThenByDescending(p => p.Id)
            .Select(p => new ManagerTransactionItemDto(
                p.Id,
                p.OrderCode,
                p.RecruiterId,
                p.Recruiter != null ? p.Recruiter.CompanyName : string.Empty,
                p.PackageId,
                p.Package != null ? p.Package.Name : string.Empty,
                p.PricePaid,
                p.Status.ToString().ToUpperInvariant(),
                p.Package != null ? p.Package.NormalPostLimit : null,
                p.Package != null ? p.Package.UrgentPostLimit : null,
                p.PurchasedAtUtc
            ))
            .ToListAsync(cancellationToken);
    }
}
