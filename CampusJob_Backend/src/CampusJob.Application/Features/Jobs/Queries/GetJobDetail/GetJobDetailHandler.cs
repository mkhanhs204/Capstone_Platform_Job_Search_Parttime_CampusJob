using CampusJob.Application.Abstractions.Caching;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.Commands.RecalculateFeaturedScores;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.Jobs.Queries.GetJobDetail;

public record GetJobDetailQuery(long JobId, string? ViewerKey = null);

public class GetJobDetailHandler
{
    private readonly IJobRepository _jobRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ICacheService? _cache;
    private readonly FeaturedJobScoringOptions _options;
    private readonly ILogger<GetJobDetailHandler>? _logger;

    public GetJobDetailHandler(
        IJobRepository jobRepository,
        ICurrentUser currentUser,
        ICacheService? cache = null,
        FeaturedJobScoringOptions? options = null,
        ILogger<GetJobDetailHandler>? logger = null)
    {
        _jobRepository = jobRepository;
        _currentUser = currentUser;
        _cache = cache;
        _options = options ?? new FeaturedJobScoringOptions();
        _logger = logger;
    }

    public async Task<Result<JobDetailDto>> HandleAsync(
        GetJobDetailQuery query, 
        CancellationToken cancellationToken = default)
    {
        var job = await _jobRepository.GetJobDetailAsync(query.JobId, cancellationToken);
        if (job is null || !JobPublicationRules.IsPublic(job, DateTime.UtcNow))
        {
            throw new AppException(ErrorCode.JobNotFound);
        }

        await TrackViewAsync(job, query.ViewerKey, cancellationToken);

        bool isSaved = false;
        bool hasApplied = false;
        if (_currentUser.IsAuthenticated && !string.IsNullOrWhiteSpace(_currentUser.UserId))
        {
            isSaved = await _jobRepository.IsJobSavedBySeekerAsync(job.Id, _currentUser.UserId, cancellationToken);
            hasApplied = await _jobRepository.HasSeekerAppliedAsync(job.Id, _currentUser.UserId, cancellationToken);
        }

        var now = DateTime.UtcNow;
        var shifts = job.JobTimeSlots
            .OrderBy(s => s.WorkDate)
            .ThenBy(s => s.StartTime)
            .Select(s =>
            {
                var remaining = JobAvailability.Remaining(new() { Job=job, JobId=job.Id, JobTimeSlot=s, JobTimeSlotId=s.Id }, now);
                return new JobShiftDetailDto(s.Id, s.WorkDate, s.StartTime, s.EndTime, s.Vacancies, remaining);
            })
            .ToList();

        var criteria = job.JobCandidateCriteria
            .Select(c => new JobCriterionDto(c.Id, c.CriterionName, c.CriterionValue, c.IsRequired))
            .ToList();

        var recruiterDto = new RecruiterSummaryDto(
            job.RecruiterId,
            job.Recruiter.CompanyName,
            job.Recruiter.CompanyAddress,
            job.Recruiter.LogoUrl ?? job.Recruiter.User?.AvatarUrl,
            job.Recruiter.IsVerified,
            RecruiterVerificationRules.ToEmployerTypeCode(job.Recruiter.VerifiedEmployerType),
            RecruiterVerificationRules.GetBadgeLabel(job.Recruiter.IsVerified, job.Recruiter.VerifiedEmployerType)
        );

        var dto = new JobDetailDto(
            job.Id,
            job.Title,
            job.Description,
            job.Requirements,
            job.Urgent,
            job.Address,
            job.Location.Y, // Latitude trong SRID 4326 (Y)
            job.Location.X, // Longitude trong SRID 4326 (X)
            job.Salary,
            job.CreatedAtUtc,
            job.ExpiredAtUtc,
            job.CategoryId,
            job.Category?.Name ?? string.Empty,
            recruiterDto,
            shifts,
            Array.Empty<JobSkillDto>(),
            criteria,
            isSaved,
            hasApplied
        ) {
            JobType=job.JobType, IsRemote=job.IsRemote, CoverImageUrl=job.CoverImageUrl, Deadline=CampusJob.Application.Features.Applications.ApplicationWorkMapping.AsUtc(job.Deadline), SalaryType=job.SalaryType,
            Vacancies=job.JobType == JobType.RecurringParttime ? job.RecurringShifts.Sum(r => r.Vacancies) : job.JobType == JobType.SpecificShift ? job.JobTimeSlots.Sum(r => r.Vacancies) : job.Vacancies,
            RemainingVacancies = job.JobType == CampusJob.Domain.Enums.JobType.ProjectDeadline && CampusJob.Application.Features.Offers.OfferDeadlinePolicy.GetMaximumDeadlineUtc(new(){Job=job,JobId=job.Id},now).HasValue ? new CampusJob.Application.Features.Offers.Models.OfferMutationSnapshot([],[],job.Applications.ToArray()).Capacity(job,now,false).Available : 0,
            RecurringShifts=job.RecurringShifts.Select(r=>{var stats=r.GetCapacityStats(now); return new JobRecurringShiftDto(r.Id,r.JobId,r.ShiftName,r.DaysOfWeek,r.StartTime,r.EndTime,r.StartDate,r.EndDate,r.Vacancies,stats.ConfirmedCount,stats.ActiveOfferedCount,JobAvailability.Remaining(new(){Job=job,JobId=job.Id,JobRecurringShift=r,JobRecurringShiftId=r.Id},now));}).ToArray()
        };

        return Result<JobDetailDto>.Success(dto);
    }

    private async Task TrackViewAsync(Job job, string? viewerKey, CancellationToken cancellationToken)
    {
        if (_cache is null)
        {
            return;
        }

        if (_currentUser.IsAuthenticated && !string.IsNullOrWhiteSpace(_currentUser.UserId))
        {
            if (string.Equals(_currentUser.UserId, job.RecruiterId, StringComparison.Ordinal))
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(viewerKey))
            {
                viewerKey = $"u:{_currentUser.UserId}";
            }
        }

        if (string.IsNullOrWhiteSpace(viewerKey))
        {
            return;
        }

        try
        {
            var key = $"jobview:{job.Id}:{viewerKey}";
            if (await _cache.ExistsAsync(key, cancellationToken))
            {
                return;
            }

            var dedupHours = Math.Max(1, _options.ViewDedupHours);
            await _cache.SetAsync(key, 1, TimeSpan.FromHours(dedupHours), cancellationToken);
            await _jobRepository.IncrementViewCountAsync(job.Id, cancellationToken);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            _logger?.LogWarning(error, "Failed to track view for job {JobId}.", job.Id);
        }
    }
}
