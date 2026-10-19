using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IJobSeekerPortfolioMediaRepository
{
    Task<JobSeeker?> GetForUpdateAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default);

    void Remove(JobSeekerPortfolioMedia portfolioMedia);
}
