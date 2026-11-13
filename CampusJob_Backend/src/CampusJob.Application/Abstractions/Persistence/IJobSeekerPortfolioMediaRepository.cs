using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IJobSeekerPortfolioMediaRepository
{
    Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default);

    Task<JobSeeker?> GetForUpdateAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default);

    void Remove(JobSeekerPortfolioMedia portfolioMedia);
}
