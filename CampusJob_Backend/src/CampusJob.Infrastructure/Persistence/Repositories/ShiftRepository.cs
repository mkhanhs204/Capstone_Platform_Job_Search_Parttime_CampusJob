using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class ShiftRepository : IShiftRepository
{
    private readonly CampusJobDbContext _dbContext;

    public ShiftRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<JobTimeSlot?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobTimeSlots
            .Include(s => s.Job)
                .ThenInclude(job => job.JobCandidateCriteria)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<JobTimeSlot>> GetByJobIdAsync(long jobId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobTimeSlots
            .Where(s => s.JobId == jobId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<JobTimeSlot>> GetAvailableShiftsByDateAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobTimeSlots
            .Include(s => s.Job)
            .Where(s => s.WorkDate == date)
            .ToListAsync(cancellationToken);
    }
}
