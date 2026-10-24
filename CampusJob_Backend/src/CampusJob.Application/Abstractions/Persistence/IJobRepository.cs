using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IJobRepository
{
    Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default);
    Task AddAsync(Job job, CancellationToken cancellationToken = default);
    Task UpdateAsync(Job job, CancellationToken cancellationToken = default);
    Task<bool> CategoryExistsAsync (int categoryId, CancellationToken cancellationToken = default);
    Task<bool> AllSkillsExistAsync(IReadOnlyCollection<long> skillIds, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Job>Items, int TotalCount)> GetRecruiterJobsPagedAsync(string recruiterId,string? keyword,JobStatus? status, bool? isHidden, JobAiModerationStatus? aiModerationStatus, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
    Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Job>> GetOverdueOpenJobsAsync(DateTime nowUtc, CancellationToken cancellationToken = default);
}
