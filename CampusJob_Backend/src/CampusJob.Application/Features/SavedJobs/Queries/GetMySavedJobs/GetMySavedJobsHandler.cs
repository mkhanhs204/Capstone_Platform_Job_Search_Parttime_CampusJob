using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.SavedJobs.DTOs;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.SavedJobs.Queries.GetMySavedJobs;

public record GetMySavedJobsQuery(int Page = 1, int PageSize = 10);

public class GetMySavedJobsHandler
{
    private readonly ISavedJobRepository _savedJobRepository;
    private readonly ICurrentUser _currentUser;

    public GetMySavedJobsHandler(
        ISavedJobRepository savedJobRepository,
        ICurrentUser currentUser)
    {
        _savedJobRepository = savedJobRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<PaginatedResult<SavedJobDto>>> HandleAsync(
        GetMySavedJobsQuery query, 
        CancellationToken cancellationToken = default)
    {
        var jobSeekerId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(jobSeekerId))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        var page = query.Page <= 0 ? 1 : query.Page;
        var pageSize = query.PageSize <= 0 ? 10 : Math.Min(query.PageSize, 50);

        var (items, totalCount) = await _savedJobRepository.GetMySavedJobsPagedAsync(
            jobSeekerId, page, pageSize, cancellationToken);

        var now = DateTime.UtcNow;

        var dtos = items.Select(s =>
        {
            var isExpired = s.Job.Status == JobStatus.Expired
                || (s.Job.ExpiredAtUtc != null && s.Job.ExpiredAtUtc <= now)
                || (s.Job.JobType == JobType.ProjectDeadline && s.Job.Deadline != null && s.Job.Deadline <= now);

            return new SavedJobDto(
                s.JobId,
                s.Job.Title,
                s.Job.Recruiter?.CompanyName ?? string.Empty,
                s.Job.Recruiter?.LogoUrl ?? s.Job.Recruiter?.User?.AvatarUrl,
                s.Job.Address,
                s.Job.Salary,
                s.Job.Urgent,
                s.Job.Status.ToString().ToUpperInvariant(),
                isExpired,
                s.SavedAtUtc,
                s.Job.Category?.Name
            ) {
                JobType=s.Job.JobType,
                IsRemote=s.Job.IsRemote,
                Deadline=CampusJob.Application.Features.Applications.ApplicationWorkMapping.AsUtc(s.Job.Deadline),
                SalaryType=s.Job.SalaryType,
                IsCompanyVerified=s.Job.Recruiter?.IsVerified ?? false,
                VerifiedEmployerType=CampusJob.Domain.Rules.RecruiterVerificationRules.ToEmployerTypeCode(s.Job.Recruiter?.VerifiedEmployerType),
                VerificationBadgeLabel=CampusJob.Domain.Rules.RecruiterVerificationRules.GetBadgeLabel(s.Job.Recruiter?.IsVerified ?? false, s.Job.Recruiter?.VerifiedEmployerType),
                IsHidden=s.Job.IsHidden,
                IsAvailable=!isExpired && JobPublicationRules.IsPublic(s.Job, now)
            };
        }).ToList();

        var paginated = new PaginatedResult<SavedJobDto>(dtos, totalCount, page, pageSize);
        return Result<PaginatedResult<SavedJobDto>>.Success(paginated);
    }
}
