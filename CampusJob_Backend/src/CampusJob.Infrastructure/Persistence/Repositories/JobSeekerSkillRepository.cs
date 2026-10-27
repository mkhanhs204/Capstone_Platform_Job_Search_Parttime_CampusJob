using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class JobSeekerSkillRepository : IJobSeekerSkillRepository
{
    private readonly CampusJobDbContext _dbContext;

    public JobSeekerSkillRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<Skill>> GetAvailableSkillsAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.Skills
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<JobSeeker?> GetForUpdateAsync(
        string jobSeekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekers
            .Include(jobSeeker => jobSeeker.JobSeekerSkills)
            .SingleOrDefaultAsync(jobSeeker => jobSeeker.Id == jobSeekerId, cancellationToken);
    }

    public async Task<IReadOnlyList<Skill>> GetByIdsAsync(
        IReadOnlyCollection<long> skillIds, CancellationToken cancellationToken = default)
    {
        if (skillIds.Count == 0)
            return Array.Empty<Skill>();

        // Track existing catalogue entities so new assignments never insert skills.
        return await _dbContext.Skills
            .Where(skill => skillIds.Contains(skill.Id))
            .ToListAsync(cancellationToken);
    }

    public void Remove(JobSeekerSkill skill) => _dbContext.JobSeekerSkills.Remove(skill);
}
