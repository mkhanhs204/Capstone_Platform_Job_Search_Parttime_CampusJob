using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IApplicationRepository
{
    Task<Domain.Entities.Application?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Domain.Entities.Application>> GetBySeekerIdAsync(string seekerId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Domain.Entities.Application>> GetByTimeSlotIdAsync(long timeSlotId, CancellationToken cancellationToken = default);
    Task AddAsync(Domain.Entities.Application application, CancellationToken cancellationToken = default);
    Task UpdateAsync(Domain.Entities.Application application, CancellationToken cancellationToken = default);
    Task<bool> HasAlreadyAppliedAsync(string seekerId, long timeSlotId, CancellationToken cancellationToken = default);
}
