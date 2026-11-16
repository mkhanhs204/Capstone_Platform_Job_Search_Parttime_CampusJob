using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IJobSeekerPortfolioMediaRepository
{
    Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default);

    Task<JobSeeker?> GetForUpdateAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default);

    Task<JobSeekerPortfolioIdempotencyRecord?> FindIdempotencyRecordAsync(
        string jobSeekerId,
        PortfolioCreationOperationType operationType,
        string idempotencyKey,
        CancellationToken cancellationToken = default);

    void AddIdempotencyRecord(JobSeekerPortfolioIdempotencyRecord record);

    void Remove(JobSeekerPortfolioMedia portfolioMedia);
}
