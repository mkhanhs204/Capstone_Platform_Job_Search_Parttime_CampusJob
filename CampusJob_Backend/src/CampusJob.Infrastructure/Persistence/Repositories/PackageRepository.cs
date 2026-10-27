using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class PackageRepository : IPackageRepository
{
    private readonly CampusJobDbContext _dbContext;

    public PackageRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<Package>> GetActivePackagesAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.Packages
            .AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.Price)
            .ToListAsync(cancellationToken);
    }

    public async Task<Package?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Packages
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id && p.IsActive, cancellationToken);
    }

    public async Task<Package?> GetByIdIncludeInactiveAsync(long id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Packages
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    public async Task<Package?> GetForUpdateAsync(long id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Packages
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Package>> GetAllPackagesAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.Packages
            .AsNoTracking()
            .OrderByDescending(p => p.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsByNameAsync(string name, CancellationToken cancellationToken = default)
    {
        var trimmed = name.Trim().ToLower();
        return await _dbContext.Packages
            .AnyAsync(p => p.Name.ToLower() == trimmed, cancellationToken);
    }

    public async Task<bool> ExistsByNameExceptIdAsync(string name, long excludedId, CancellationToken cancellationToken = default)
    {
        var trimmed = name.Trim().ToLower();
        return await _dbContext.Packages
            .AnyAsync(p => p.Id != excludedId && p.Name.ToLower() == trimmed, cancellationToken);
    }

    public async Task<bool> HasPurchasesAsync(long packageId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.RecruiterPackagePurchases
            .AnyAsync(p => p.PackageId == packageId, cancellationToken);
    }

    public async Task AddAsync(Package package, CancellationToken cancellationToken = default)
    {
        await _dbContext.Packages.AddAsync(package, cancellationToken);
    }

    public Task UpdateAsync(Package package, CancellationToken cancellationToken = default)
    {
        _dbContext.Packages.Update(package);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Package package, CancellationToken cancellationToken = default)
    {
        _dbContext.Packages.Remove(package);
        return Task.CompletedTask;
    }
}
