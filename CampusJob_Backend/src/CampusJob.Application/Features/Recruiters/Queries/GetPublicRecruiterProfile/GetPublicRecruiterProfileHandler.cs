using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Applications;
using CampusJob.Application.Features.Jobs;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Recruiters.DTOs;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Recruiters.Queries.GetPublicRecruiterProfile;

public sealed class GetPublicRecruiterProfileHandler(
    IRecruiterRepository recruiterRepository,
    IJobRepository jobRepository,
    IClock clock)
{
    private const int JobsPageSize = 6;

    public async Task<PublicRecruiterProfileDto> HandleAsync(
        string id, int page, CancellationToken cancellationToken = default)
    {
        var recruiter = await recruiterRepository.GetByIdWithUserAsync(id, cancellationToken);
        if (recruiter is null || recruiter.User?.AccountStatus != AccountStatus.Active)
            throw new AppException(ErrorCode.RecruiterNotFound);

        var publications = await jobRepository.GetPublicRecruiterJobsAsync(recruiter.Id, cancellationToken);
        var now = clock.UtcNow;
        var criteria = new JobSearchCriteriaDto();
        var jobs = new List<(PublicRecruiterJobDto Summary, DateTime CreatedAtUtc)>(publications.Count);
        foreach (var job in publications)
        {
            if (JobExpirationRules.IsExpired(job, now))
                continue;

            var capacity = JobCapacityMetrics.Evaluate(job, criteria, now);
            if (!capacity.HasOpenTarget)
                continue;

            var nextShift = capacity.NextOccurrence;
            jobs.Add((new PublicRecruiterJobDto(
                job.Id,
                job.Title,
                JobStatus.Open,
                job.JobType,
                job.SalaryType,
                job.Salary,
                job.Address,
                job.IsRemote,
                job.Urgent,
                ApplicationWorkMapping.AsUtc(job.Deadline),
                nextShift?.WorkDate,
                nextShift?.StartTime,
                nextShift?.EndTime), job.CreatedAtUtc));
        }

        var lastPage = Math.Max(1, (int)Math.Ceiling(jobs.Count / (double)JobsPageSize));
        var pageNumber = Math.Clamp(page, 1, lastPage);
        var pageItems = jobs.OrderByDescending(item => item.Summary.Urgent)
            .ThenByDescending(item => item.CreatedAtUtc)
            .ThenByDescending(item => item.Summary.Id)
            .Skip((pageNumber - 1) * JobsPageSize)
            .Take(JobsPageSize)
            .Select(item => item.Summary)
            .ToArray();
        var employerType = recruiter.IsVerified
            ? recruiter.VerifiedEmployerType ?? recruiter.EmployerType
            : recruiter.EmployerType;
        var location = recruiter.GetCompanyMapLocation();

        return new PublicRecruiterProfileDto(
            recruiter.Id,
            recruiter.CompanyName,
            string.IsNullOrWhiteSpace(recruiter.LogoUrl) ? recruiter.User.AvatarUrl : recruiter.LogoUrl,
            recruiter.CompanyAddress,
            recruiter.Description,
            RecruiterVerificationRules.IsValidHttpUrl(recruiter.WebsiteUrl) ? recruiter.WebsiteUrl?.Trim() : null,
            RecruiterVerificationRules.ToEmployerTypeCode(employerType),
            recruiter.IsVerified,
            RecruiterVerificationRules.GetBadgeLabel(recruiter.IsVerified, recruiter.VerifiedEmployerType),
            jobs.Count,
            new PaginatedResult<PublicRecruiterJobDto>(pageItems, jobs.Count, pageNumber, JobsPageSize),
            location?.Latitude,
            location?.Longitude);
    }
}
