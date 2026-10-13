using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IApplicationRepository
{
    Task<Domain.Entities.Application?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Domain.Entities.Application>> GetBySeekerIdAsync(Guid seekerId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Domain.Entities.Application>> GetByTimeSlotIdAsync(Guid timeSlotId, CancellationToken cancellationToken = default);
    Task AddAsync(Domain.Entities.Application application, CancellationToken cancellationToken = default);
    Task UpdateAsync(Domain.Entities.Application application, CancellationToken cancellationToken = default);
    Task<bool> HasAlreadyAppliedAsync(Guid seekerId, Guid timeSlotId, CancellationToken cancellationToken = default);
}
