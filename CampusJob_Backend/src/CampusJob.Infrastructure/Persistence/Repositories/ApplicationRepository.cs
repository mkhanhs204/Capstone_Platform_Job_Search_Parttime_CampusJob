using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class ApplicationRepository : IApplicationRepository
{
    private readonly CampusJobDbContext _dbContext;

    public ApplicationRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Domain.Entities.Application?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.User)
            .Include(a => a.JobTimeSlot)
                .ThenInclude(ts => ts.Job)
                    .ThenInclude(j => j.Recruiter)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Domain.Entities.Application>> GetBySeekerIdAsync(string seekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .Include(a => a.JobTimeSlot)
                .ThenInclude(ts => ts.Job)
            .Where(a => a.JobSeekerId == seekerId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Domain.Entities.Application>> GetByTimeSlotIdAsync(long timeSlotId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.User)
            .Where(a => a.JobTimeSlotId == timeSlotId)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Domain.Entities.Application application, CancellationToken cancellationToken = default)
    {
        await _dbContext.Applications.AddAsync(application, cancellationToken);
    }

    public Task UpdateAsync(Domain.Entities.Application application, CancellationToken cancellationToken = default)
    {
        _dbContext.Applications.Update(application);
        return Task.CompletedTask;
    }

    public async Task<bool> HasAlreadyAppliedAsync(string seekerId, long timeSlotId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .AnyAsync(a => a.JobSeekerId == seekerId && a.JobTimeSlotId == timeSlotId, cancellationToken);
    }
}
