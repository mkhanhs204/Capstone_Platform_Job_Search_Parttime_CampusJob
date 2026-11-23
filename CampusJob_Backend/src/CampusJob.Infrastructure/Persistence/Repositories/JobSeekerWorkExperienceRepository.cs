using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class JobSeekerWorkExperienceRepository(CampusJobDbContext context) : IJobSeekerWorkExperienceRepository
{
    public async Task<(IReadOnlyCollection<JobSeekerWorkExperience> Items, int TotalCount)> ListOwnedAsync(
        string owner, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = context.JobSeekerWorkExperiences.AsNoTracking().Include(e => e.Evidence).Where(experience => experience.JobSeekerId == owner);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(experience => experience.IsCurrent)
            .ThenByDescending(experience => experience.StartDate).ThenByDescending(experience => experience.Id)
            .Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, totalCount);
    }

    public Task<JobSeekerWorkExperience?> GetOwnedAsync(string owner, long id, bool tracking,
        CancellationToken cancellationToken = default)
    {
        var query = context.JobSeekerWorkExperiences.Include(e => e.Evidence).AsQueryable();
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(experience => experience.Id == id && experience.JobSeekerId == owner, cancellationToken);
    }

    public void Add(JobSeekerWorkExperience experience) => context.JobSeekerWorkExperiences.Add(experience);
    public async Task<JobSeekerWorkExperience?> GetOwnedForUpdateAsync(string owner, long id, CancellationToken cancellationToken = default)
    {
        if (context.Database.CurrentTransaction is null) throw new InvalidOperationException("Evidence changes require an active transaction.");
        var rows = await context.JobSeekerWorkExperiences
            .FromSqlInterpolated($"SELECT * FROM jobseeker_work_experiences WHERE id = {id} AND jobseeker_id = {owner} FOR UPDATE")
            .AsTracking().ToListAsync(cancellationToken);
        var experience = rows.SingleOrDefault();
        if (experience is null || !string.Equals(experience.JobSeekerId, owner, StringComparison.Ordinal)) return null;
        // Refresh a possibly tracked preflight read after waiting for a competing writer.
        await context.Entry(experience).ReloadAsync(cancellationToken);
        await context.Entry(experience).Collection(e => e.Evidence).Query().LoadAsync(cancellationToken);
        return experience;
    }
    public void Remove(JobSeekerWorkExperience experience) => context.JobSeekerWorkExperiences.Remove(experience);
}
