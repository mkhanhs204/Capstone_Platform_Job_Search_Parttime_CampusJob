using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.Commands.RecalculateFeaturedScores;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Jobs.Queries.GetFeaturedJobs;

public record GetFeaturedJobsQuery(int Limit = 6);

public class GetFeaturedJobsHandler
{
    private readonly IJobRepository _jobRepository;
    private readonly ICurrentUser _currentUser;
    private readonly FeaturedJobScoringOptions _options;

    public GetFeaturedJobsHandler(
        IJobRepository jobRepository,
        ICurrentUser currentUser,
        FeaturedJobScoringOptions? options = null)
    {
        _jobRepository = jobRepository;
        _currentUser = currentUser;
        _options = options ?? new FeaturedJobScoringOptions();
    }

    public async Task<Result<IReadOnlyList<JobSummaryDto>>> HandleAsync(
        GetFeaturedJobsQuery query, 
        CancellationToken cancellationToken = default)
    {
        var limit = query.Limit <= 0 ? 6 : Math.Min(query.Limit, 20);
        var maxPerRecruiter = _options.MaxJobsPerRecruiter <= 0 ? 2 : _options.MaxJobsPerRecruiter;
        var jobs = await _jobRepository.GetFeaturedJobsAsync(limit, maxPerRecruiter, cancellationToken);
        var now = DateTime.UtcNow;

        HashSet<long>? savedJobIds = null;
        if (_currentUser.IsAuthenticated && !string.IsNullOrWhiteSpace(_currentUser.UserId))
        {
            savedJobIds = await _jobRepository.GetSavedJobIdsBySeekerAsync(_currentUser.UserId, cancellationToken);
        }

        var dtos = new List<JobSummaryDto>(jobs.Count);
        foreach (var job in jobs)
        {
            bool isSaved = savedJobIds is not null && savedJobIds.Contains(job.Id);

            var nextShift = JobSearchSchedule.NextAvailableOccurrence(job, new JobSearchCriteriaDto(), now);

            var availableShiftsCount = JobAvailability.Count(job, now);

            // Phương án 1: Tự động ẩn các tin nổi bật nếu đã kín toàn bộ ca
            if (availableShiftsCount <= 0)
            {
                continue;
            }

            dtos.Add(new JobSummaryDto(
                job.Id,
                job.Title,
                job.Recruiter.CompanyName,
                job.Recruiter.LogoUrl ?? job.Recruiter.User?.AvatarUrl,
                job.CategoryId,
                job.Category?.Name ?? string.Empty,
                job.Address,
                job.Location.Y,
                job.Location.X,
                job.Salary,
                job.Urgent,
                DistanceKm: null,
                nextShift?.WorkDate,
                nextShift?.StartTime,
                nextShift?.EndTime,
                availableShiftsCount,
                MatchScore: null,
                isSaved,
                job.CreatedAtUtc
            ) {
                JobType = job.JobType,
                IsRemote = job.IsRemote,
                CoverImageUrl = job.CoverImageUrl,
                Deadline = CampusJob.Application.Features.Applications.ApplicationWorkMapping.AsUtc(job.Deadline),
                SalaryType = job.SalaryType,
                IsCompanyVerified = job.Recruiter?.IsVerified ?? false,
                VerifiedEmployerType = RecruiterVerificationRules.ToEmployerTypeCode(job.Recruiter?.VerifiedEmployerType),
                VerificationBadgeLabel = RecruiterVerificationRules.GetBadgeLabel(job.Recruiter?.IsVerified ?? false, job.Recruiter?.VerifiedEmployerType)
            });
        }

        return Result<IReadOnlyList<JobSummaryDto>>.Success(dtos);
    }
}
