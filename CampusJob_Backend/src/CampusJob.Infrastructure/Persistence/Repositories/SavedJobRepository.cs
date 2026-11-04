using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class SavedJobRepository : ISavedJobRepository
{
    private readonly CampusJobDbContext _dbContext;

    public SavedJobRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<bool> ExistsAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.SavedJobs
            .AnyAsync(s => s.JobId == jobId && s.JobSeekerId == jobSeekerId, cancellationToken);
    }

    public async Task<SavedJob?> GetAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.SavedJobs
            .FirstOrDefaultAsync(s => s.JobId == jobId && s.JobSeekerId == jobSeekerId, cancellationToken);
    }

    public async Task AddAsync(SavedJob savedJob, CancellationToken cancellationToken = default)
    {
        await _dbContext.SavedJobs.AddAsync(savedJob, cancellationToken);
    }

    public Task DeleteAsync(SavedJob savedJob, CancellationToken cancellationToken = default)
    {
        _dbContext.SavedJobs.Remove(savedJob);
        return Task.CompletedTask;
    }

    public async Task<(IReadOnlyList<SavedJob> Items, int TotalCount)> GetMySavedJobsPagedAsync(
        string jobSeekerId, 
        int pageNumber, 
        int pageSize, 
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.SavedJobs
            .AsNoTracking()
            .Include(s => s.Job)
                .ThenInclude(j => j.Category)
            .Include(s => s.Job)
                .ThenInclude(j => j.Recruiter)
                    .ThenInclude(r => r.User)
            .Where(s => s.JobSeekerId == jobSeekerId)
            .OrderByDescending(s => s.SavedAtUtc)
            .ThenByDescending(s => s.JobId);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}
