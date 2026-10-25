using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IPackageRepository
{
    Task<IReadOnlyList<Package>> GetActivePackagesAsync(CancellationToken cancellationToken = default);
    Task<Package?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<Package?> GetByIdIncludeInactiveAsync(long id, CancellationToken cancellationToken = default);
    Task<Package?> GetForUpdateAsync(long id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Package>> GetAllPackagesAsync(CancellationToken cancellationToken = default);
    Task<bool> ExistsByNameAsync(string name, CancellationToken cancellationToken = default);
    Task<bool> ExistsByNameExceptIdAsync(string name, long excludedId, CancellationToken cancellationToken = default);
    Task<bool> HasPurchasesAsync(long packageId, CancellationToken cancellationToken = default);
    Task AddAsync(Package package, CancellationToken cancellationToken = default);
    Task UpdateAsync(Package package, CancellationToken cancellationToken = default);
    Task DeleteAsync(Package package, CancellationToken cancellationToken = default);
}
