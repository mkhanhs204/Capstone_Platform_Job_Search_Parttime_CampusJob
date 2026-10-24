using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface ISavedJobRepository
{
    Task<bool> ExistsAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default);
    Task<SavedJob?> GetAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default);
    Task AddAsync(SavedJob savedJob, CancellationToken cancellationToken = default);
    Task DeleteAsync(SavedJob savedJob, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<SavedJob> Items, int TotalCount)> GetMySavedJobsPagedAsync(
        string jobSeekerId, 
        int pageNumber, 
        int pageSize, 
        CancellationToken cancellationToken = default);
}
