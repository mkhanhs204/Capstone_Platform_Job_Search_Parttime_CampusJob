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

    public async Task<JobSeeker?> GetForUpdateAsync(string jobSeekerId, CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null)
            throw new InvalidOperationException("CV updates require an active transaction.");

        // Lock the parent even when no CV exists yet. Materialize before further LINQ so
        // EF does not compose a derived table around MySQL's locking clause.
        var profiles = await _dbContext.JobSeekers
            .FromSqlInterpolated($"SELECT * FROM jobseeker WHERE id = {jobSeekerId} FOR UPDATE")
            .AsTracking().ToListAsync(cancellationToken);
        var profile = profiles.SingleOrDefault();
        if (profile is null) return null;

        var cvs = await _dbContext.JobSeekerCvs
            .FromSqlInterpolated($"SELECT * FROM jobseeker_cv WHERE jobseeker_id = {jobSeekerId} FOR UPDATE")
            .AsTracking().ToListAsync(cancellationToken);
        profile.JobSeekerCv = cvs.SingleOrDefault();
        return profile;
    }

    public void Remove(JobSeekerCv cv) => _dbContext.JobSeekerCvs.Remove(cv);
}
