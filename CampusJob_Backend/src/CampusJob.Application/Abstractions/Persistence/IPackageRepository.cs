using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IPackageRepository
{
    Task<IReadOnlyList<Package>> GetActivePackagesAsync(CancellationToken cancellationToken = default);
    Task<Package?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
}
