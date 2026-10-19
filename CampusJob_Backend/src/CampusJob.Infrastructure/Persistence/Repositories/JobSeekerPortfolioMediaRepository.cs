using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class JobSeekerPortfolioMediaRepository : IJobSeekerPortfolioMediaRepository
{
    private readonly CampusJobDbContext _dbContext;

    public JobSeekerPortfolioMediaRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<JobSeeker?> GetForUpdateAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekers
            .Include(jobSeeker => jobSeeker.JobSeekerPortfolioMedia)
            .SingleOrDefaultAsync(jobSeeker => jobSeeker.Id == jobSeekerId, cancellationToken);
    }

    public void Remove(JobSeekerPortfolioMedia portfolioMedia)
    {
        _dbContext.JobSeekerPortfolioMedia.Remove(portfolioMedia);
    }
}
