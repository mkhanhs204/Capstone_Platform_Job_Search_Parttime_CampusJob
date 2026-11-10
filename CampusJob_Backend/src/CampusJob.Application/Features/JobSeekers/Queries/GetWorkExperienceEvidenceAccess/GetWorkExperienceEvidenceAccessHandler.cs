using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.JobSeekers.Queries.GetWorkExperienceEvidenceAccess;

public sealed record GetWorkExperienceEvidenceAccessQuery(long WorkExperienceId, long EvidenceId);
public sealed record GetCandidateWorkExperienceEvidenceAccessQuery(long JobId, long ApplicationId, long WorkExperienceId, long EvidenceId);
public sealed record WorkExperienceEvidenceAccessDto(string AccessUrl, DateTime ExpiresAtUtc);

public sealed class GetWorkExperienceEvidenceAccessHandler(ICurrentUser currentUser, IJobSeekerWorkExperienceRepository experiences,
    IWorkExperienceEvidenceStorage storage, IJobRepository jobs, IApplicationRepository applications)
{
    public Task<Result<WorkExperienceEvidenceAccessDto>> HandleAsync(GetWorkExperienceEvidenceAccessQuery query, CancellationToken token = default) =>
        AccessAsync(RequireIdentity(), query.WorkExperienceId, query.EvidenceId, token);

    public async Task<Result<WorkExperienceEvidenceAccessDto>> HandleRecruiterAsync(GetCandidateWorkExperienceEvidenceAccessQuery query, CancellationToken token = default)
    {
        var actor = RequireIdentity();
        var job = await jobs.GetByIdAsync(query.JobId, token) ?? throw new AppException(ErrorCode.JobNotFound);
        if (!string.Equals(job.RecruiterId, actor, StringComparison.Ordinal)) throw new AppException(ErrorCode.JobForbidden);
        var application = await applications.GetCandidateApplicationDetailAsync(query.JobId, query.ApplicationId, token);
        if (application is null || application.Id != query.ApplicationId || application.JobId != query.JobId)
            throw new AppException(ErrorCode.ApplicationNotFound);
        // Application-related access is allowed for its owning recruiter even when the profile is hidden.
        return await AccessAsync(application.JobSeekerId, query.WorkExperienceId, query.EvidenceId, token);
    }
    private async Task<Result<WorkExperienceEvidenceAccessDto>> AccessAsync(string owner, long experienceId, long evidenceId, CancellationToken token)
    {
        var experience = await experiences.GetOwnedAsync(owner, experienceId, false, token)
            ?? throw new AppException(ErrorCode.WorkExperienceNotFound);
        var item = experience.Evidence.SingleOrDefault(e => e.Id == evidenceId)
            ?? throw new AppException(ErrorCode.WorkExperienceEvidenceNotFound);
        var access = await storage.CreateReadAccessAsync(item.StorageReference, owner, experienceId, token);
        return Result<WorkExperienceEvidenceAccessDto>.Success(new(access.Url, access.ExpiresAtUtc));
    }
    private string RequireIdentity() => currentUser.IsAuthenticated && !string.IsNullOrWhiteSpace(currentUser.UserId)
        ? currentUser.UserId : throw new AppException(ErrorCode.AuthenticationRequired);
}
