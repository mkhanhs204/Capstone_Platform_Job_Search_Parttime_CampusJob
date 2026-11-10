using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IJobSeekerWorkExperienceRepository
{
    Task<(IReadOnlyCollection<JobSeekerWorkExperience> Items, int TotalCount)> ListOwnedAsync(
        string owner, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
    Task<JobSeekerWorkExperience?> GetOwnedAsync(string owner, long id, bool tracking,
        CancellationToken cancellationToken = default);
    void Add(JobSeekerWorkExperience experience);
    Task<JobSeekerWorkExperience?> GetOwnedForUpdateAsync(string owner, long id, CancellationToken cancellationToken = default);
    void Remove(JobSeekerWorkExperience experience);
}
