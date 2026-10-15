using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IShiftRepository
{
    Task<JobTimeSlot?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<JobTimeSlot>> GetByJobIdAsync(long jobId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<JobTimeSlot>> GetAvailableShiftsByDateAsync(DateOnly date, CancellationToken cancellationToken = default);
}
