using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class JobSeekerCvRepository : IJobSeekerCvRepository
{
    private readonly CampusJobDbContext _dbContext;

    public JobSeekerCvRepository(CampusJobDbContext dbContext) => _dbContext = dbContext;

    public async Task<JobSeeker?> GetForReadAsync(string jobSeekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekers.AsNoTracking()
            .Include(profile => profile.JobSeekerCv)
            .SingleOrDefaultAsync(profile => profile.Id == jobSeekerId, cancellationToken);
    }
}
