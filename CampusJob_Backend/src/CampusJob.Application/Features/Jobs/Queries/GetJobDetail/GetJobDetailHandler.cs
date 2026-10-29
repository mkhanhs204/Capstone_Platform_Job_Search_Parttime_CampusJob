using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Jobs.Queries.GetJobDetail;

public record GetJobDetailQuery(long JobId);

public class GetJobDetailHandler
{
    private readonly IJobRepository _jobRepository;
    private readonly ICurrentUser _currentUser;

    public GetJobDetailHandler(IJobRepository jobRepository, ICurrentUser currentUser)
    {
        _jobRepository = jobRepository;
        _currentUser = currentUser;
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
                var occupied = s.Applications.Count(a => a.Status == ApplicationStatus.Confirmed 
                    || (a.Status == ApplicationStatus.Offered && a.OfferExpiresAtUtc > now));
                var remaining = Math.Max(0, s.Vacancies - occupied);
                return new JobShiftDetailDto(s.Id, s.WorkDate, s.StartTime, s.EndTime, s.Vacancies, remaining);
            })
            .ToList();

        var skills = job.JobRequiredSkills
            .Select(s => new JobSkillDto(s.SkillId, s.Skill?.Name ?? string.Empty, s.MinimumLevel?.ToString()))
            .ToList();

        var criteria = job.JobCandidateCriteria
            .Select(c => new JobCriterionDto(c.Id, c.CriterionName, c.CriterionValue, c.IsRequired))
            .ToList();

        var recruiterDto = new RecruiterSummaryDto(
            job.RecruiterId,
            job.Recruiter.CompanyName,
            job.Recruiter.CompanyAddress,
            job.Recruiter.LogoUrl ?? job.Recruiter.User?.AvatarUrl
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
            skills,
            criteria,
            isSaved,
            hasApplied
        );

        return Result<JobDetailDto>.Success(dto);
    }
}
