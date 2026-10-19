using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IJobSeekerRepository
{
    Task<JobSeeker?> GetProfileWorkspaceAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default);

    Task<JobSeeker?> GetForUpdateAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default);
}
