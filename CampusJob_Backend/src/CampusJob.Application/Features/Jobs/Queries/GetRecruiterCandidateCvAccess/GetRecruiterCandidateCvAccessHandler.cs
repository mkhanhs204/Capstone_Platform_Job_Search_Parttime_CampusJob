using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Applications.DTOs;

namespace CampusJob.Application.Features.Jobs.Queries.GetRecruiterCandidateCvAccess;

public sealed record GetRecruiterCandidateCvAccessQuery(long JobId, long ApplicationId, bool Download = false);

public sealed class GetRecruiterCandidateCvAccessHandler(ICurrentUser currentUser, IJobRepository jobs,
    IApplicationRepository applications, IProtectedDocumentStorage storage)
{
    public async Task<Result<ApplicationCvAccessDto>> HandleAsync(GetRecruiterCandidateCvAccessQuery query, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUser.UserId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        JobPostingValidationRules.EnsurePositiveJobAndApplicationId(query.JobId, query.ApplicationId);
        var job = await jobs.GetByIdAsync(query.JobId, cancellationToken)
            ?? throw new AppException(ErrorCode.JobNotFound);
        if (!string.Equals(job.RecruiterId, currentUser.UserId, StringComparison.Ordinal))
            throw new AppException(ErrorCode.JobForbidden);
        var application = await applications.GetCandidateApplicationDetailAsync(query.JobId, query.ApplicationId, cancellationToken);
        if (application is null || application.Id != query.ApplicationId || application.JobId != query.JobId)
            throw new AppException(ErrorCode.ApplicationNotFound);
        if (string.IsNullOrWhiteSpace(application.CvSnapshotUrl))
            throw new AppException(ErrorCode.ApplicationCvSnapshotNotFound);
        // The CV belongs to the seeker, even though the authorized reader is the recruiter.
        var access = await storage.CreateReadAccessAsync(application.CvSnapshotUrl, application.JobSeekerId, query.Download, cancellationToken);
        return Result<ApplicationCvAccessDto>.Success(new(access.Url, access.ExpiresAtUtc));
    }
}
