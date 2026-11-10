using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class JobSeekerWorkExperienceRepository(CampusJobDbContext context) : IJobSeekerWorkExperienceRepository
{
    public async Task<(IReadOnlyCollection<JobSeekerWorkExperience> Items, int TotalCount)> ListOwnedAsync(
        string owner, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = context.JobSeekerWorkExperiences.AsNoTracking().Where(experience => experience.JobSeekerId == owner);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(experience => experience.IsCurrent)
            .ThenByDescending(experience => experience.StartDate).ThenByDescending(experience => experience.Id)
            .Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, totalCount);
    }

    public Task<JobSeekerWorkExperience?> GetOwnedAsync(string owner, long id, bool tracking,
        CancellationToken cancellationToken = default)
    {
        var query = context.JobSeekerWorkExperiences.AsQueryable();
        if (!tracking) query = query.AsNoTracking();
        return query.SingleOrDefaultAsync(experience => experience.Id == id && experience.JobSeekerId == owner, cancellationToken);
    }

    public void Add(JobSeekerWorkExperience experience) => context.JobSeekerWorkExperiences.Add(experience);
    public void Remove(JobSeekerWorkExperience experience) => context.JobSeekerWorkExperiences.Remove(experience);
}
