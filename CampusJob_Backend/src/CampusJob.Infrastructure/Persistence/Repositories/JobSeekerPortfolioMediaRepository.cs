using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class JobSeekerPortfolioMediaRepository : IJobSeekerPortfolioMediaRepository
{
    private readonly CampusJobDbContext _dbContext;

    public JobSeekerPortfolioMediaRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
        _dbContext.JobSeekers.AnyAsync(profile => profile.Id == jobSeekerId, cancellationToken);

    public async Task<JobSeeker?> GetForUpdateAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Portfolio changes require an active transaction.");

        // Lock the owner even for an empty portfolio. All portfolio writers take this lock first.
        var profiles = await _dbContext.JobSeekers
            .FromSqlInterpolated($"SELECT * FROM jobseeker WHERE id = {jobSeekerId} FOR UPDATE")
            .AsTracking().ToListAsync(cancellationToken);
        var profile = profiles.SingleOrDefault();
        if (profile is null) return null;

        await _dbContext.Entry(profile).ReloadAsync(cancellationToken);
        // A preflight read may already be tracked. Re-read the collection after waiting for the
        // owner lock, including concurrent deletions, rather than reusing that stale collection.
        foreach (var entry in _dbContext.ChangeTracker.Entries<JobSeekerPortfolioMedia>()
            .Where(entry => entry.Entity.JobSeekerId == jobSeekerId).ToArray())
            entry.State = EntityState.Detached;
        profile.JobSeekerPortfolioMedia = await _dbContext.JobSeekerPortfolioMedia
            .AsTracking().Where(media => media.JobSeekerId == jobSeekerId)
            .OrderBy(media => media.DisplayOrder).ThenBy(media => media.Id).ToListAsync(cancellationToken);
        return profile;
    }

    public Task<JobSeekerPortfolioIdempotencyRecord?> FindIdempotencyRecordAsync(
        string jobSeekerId,
        PortfolioCreationOperationType operationType,
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        _dbContext.JobSeekerPortfolioIdempotencyRecords
            .AsNoTracking()
            .SingleOrDefaultAsync(
                record => record.JobSeekerId == jobSeekerId
                    && record.OperationType == operationType
                    && record.IdempotencyKey == idempotencyKey,
                cancellationToken);

    public void AddIdempotencyRecord(JobSeekerPortfolioIdempotencyRecord record)
    {
        _dbContext.JobSeekerPortfolioIdempotencyRecords.Add(record);
    }

    public void Remove(JobSeekerPortfolioMedia portfolioMedia)
    {
        _dbContext.JobSeekerPortfolioMedia.Remove(portfolioMedia);
    }
}
