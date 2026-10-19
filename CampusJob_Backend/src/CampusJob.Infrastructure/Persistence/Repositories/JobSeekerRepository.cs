using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class JobSeekerRepository : IJobSeekerRepository
{
    private readonly CampusJobDbContext _dbContext;

    public JobSeekerRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<JobSeeker?> GetProfileWorkspaceAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekers
            .AsNoTracking()
            .AsSplitQuery()
            .Include(jobSeeker => jobSeeker.User)
            .Include(jobSeeker => jobSeeker.JobSeekerSkills)
                .ThenInclude(jobSeekerSkill => jobSeekerSkill.Skill)
            .Include(jobSeeker => jobSeeker.JobSeekerPortfolioMedia)
            .Include(jobSeeker => jobSeeker.JobSeekerCv)
            .SingleOrDefaultAsync(jobSeeker => jobSeeker.Id == jobSeekerId, cancellationToken);
    }

    public async Task<JobSeeker?> GetForUpdateAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekers
            .SingleOrDefaultAsync(jobSeeker => jobSeeker.Id == jobSeekerId, cancellationToken);
    }
}
