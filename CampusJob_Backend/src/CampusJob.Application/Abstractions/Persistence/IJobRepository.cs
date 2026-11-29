using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IJobRepository
{
    Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<Job?> GetJobDetailAsync(long id, CancellationToken cancellationToken = default) => GetByIdAsync(id, cancellationToken);
    Task<IReadOnlyList<Job>> GetFeaturedJobsAsync(int limit = 6, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(Array.Empty<Job>());
    Task<IReadOnlyList<Job>> GetFeaturedJobsAsync(int limit, int maxJobsPerRecruiter, CancellationToken cancellationToken = default) => GetFeaturedJobsAsync(limit, cancellationToken);
    Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Category>>(Array.Empty<Category>());
    Task<bool> IsJobSavedBySeekerAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    Task<bool> HasSeekerAppliedAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    Task<HashSet<long>> GetSavedJobIdsBySeekerAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new HashSet<long>());

    Task<IReadOnlyList<Job>> SearchActiveJobsAsync(JobSearchCriteriaDto criteria, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(Array.Empty<Job>());
    Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Job>> GetCandidateJobsForMatchingAsync(
        double seekerLatitude,
        double seekerLongitude,
        double maxDistanceKm,
        int candidateLimit = 300,
        CancellationToken cancellationToken = default)
        => GetActiveJobsAsync(cancellationToken);
    Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Job>> GetPublicRecruiterJobsAsync(string recruiterId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Job>>(Array.Empty<Job>());
    Task AddAsync(Job job, CancellationToken cancellationToken = default);
    Task UpdateAsync(Job job, CancellationToken cancellationToken = default);
    Task ValidateShiftChangesForUpdateAsync(Job job, DateTime nowUtc, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();
    Task<bool> HasActiveOffersForJobForUpdateAsync(long jobId, DateTime nowUtc, CancellationToken cancellationToken = default)
        => Task.FromResult(false);
    Task<bool> HasApplicationsForJobForUpdateAsync(long jobId, CancellationToken cancellationToken = default)
        => Task.FromResult(false);
    Task<bool> CategoryExistsAsync(int categoryId, CancellationToken cancellationToken = default) => Task.FromResult(true);
    Task<(IReadOnlyList<Job> Items, int TotalCount)> GetRecruiterJobsPagedAsync(string recruiterId, string? keyword, JobStatus? status, bool? isHidden, JobAiModerationStatus? aiModerationStatus, int pageNumber, int pageSize, CancellationToken cancellationToken = default) => Task.FromResult<(IReadOnlyList<Job> Items, int TotalCount)>((Array.Empty<Job>(), 0));
    Task<(IReadOnlyList<Job> Items, int TotalCount)> GetRecruiterJobsPagedAsync(string recruiterId, string? keyword, JobStatus? status, bool? isHidden, JobAiModerationStatus? aiModerationStatus, RecruiterJobModerationFilter? moderationFilter, bool publicOnly, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
        => GetRecruiterJobsPagedAsync(recruiterId, keyword, status, isHidden, aiModerationStatus, pageNumber, pageSize, cancellationToken);
    Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default) => GetByIdAsync(id, cancellationToken);
    Task<IReadOnlyList<Job>> GetOverdueOpenJobsAsync(DateTime nowUtc, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(Array.Empty<Job>());

    Task<IReadOnlyList<FeaturedScoreInputDto>> GetFeaturedScoreInputsAsync(
        DateTime nowUtc, long afterId, int batchSize, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<FeaturedScoreInputDto>>(Array.Empty<FeaturedScoreInputDto>());

    Task UpdateFeaturedScoresAsync(
        IReadOnlyDictionary<long, double> scores, DateTime nowUtc, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    Task<int> ResetIneligibleFeaturedScoresAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
        => Task.FromResult(0);

    Task IncrementViewCountAsync(long jobId, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    Task<string?> GetLatestModerationReasonAsync(long jobId, CancellationToken cancellationToken = default)
        => Task.FromResult<string?>(null);

    async Task<LatestJobModerationActionInfo?> GetLatestModerationActionAsync(long jobId, CancellationToken cancellationToken = default)
    {
        var reason = await GetLatestModerationReasonAsync(jobId, cancellationToken);
        return string.IsNullOrWhiteSpace(reason)
            ? null
            : new LatestJobModerationActionInfo(reason, null, DateTime.MinValue);
    }

    Task<int> CountDraftJobsByRecruiterAsync(string recruiterId, CancellationToken cancellationToken = default)
        => Task.FromResult(0);

    Task DeleteAsync(Job job, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

public sealed record LatestJobModerationActionInfo(
    string? Reason,
    string? NewStatus,
    DateTime CreatedAtUtc);
