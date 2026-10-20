using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Threading;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class JobRepository : IJobRepository
{
    private readonly CampusJobDbContext _dbContext;

    public JobRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Jobs
            .Include(j => j.Recruiter)
            .Include(j => j.JobTimeSlots)
            .FirstOrDefaultAsync(j => j.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.Jobs
            .Include(j => j.JobTimeSlots)
            .Where(j => j.Status == JobStatus.Open)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Jobs
            .Where(j => j.RecruiterId == recruiterId)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Job job, CancellationToken cancellationToken = default)
    {
        await _dbContext.Jobs.AddAsync(job, cancellationToken);
    }

    public Task UpdateAsync(Job job, CancellationToken cancellationToken = default)
    {
        _dbContext.Jobs.Update(job);
        return Task.CompletedTask;
    }

    public async Task<bool> CategoryExistsAsync(int categoryId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Categories.AnyAsync(c => c.Id == categoryId, cancellationToken);
    }

    public async Task<bool> AllSkillsExistAsync(IReadOnlyCollection<long> skillIds, CancellationToken cancellationToken = default)
    {
        if(skillIds.Count == 0)
        {
            return true;
        }
        var distinctIds = skillIds.Distinct().ToList();
        var existingCount = await _dbContext.Skills.CountAsync(s => distinctIds.Contains(s.Id), cancellationToken);

        return existingCount == distinctIds.Count;
    }
}
