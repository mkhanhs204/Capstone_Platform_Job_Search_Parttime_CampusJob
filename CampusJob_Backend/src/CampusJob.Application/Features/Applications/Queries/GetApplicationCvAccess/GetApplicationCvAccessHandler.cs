using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Applications.DTOs;

namespace CampusJob.Application.Features.Applications.Queries.GetApplicationCvAccess;

public class GetApplicationCvAccessHandler(
    ICurrentUser currentUser,
    IApplicationRepository applicationRepository,
    IProtectedDocumentStorage storage)
{
    public async Task<Result<ApplicationCvAccessDto>> HandleAsync(
        GetApplicationCvAccessQuery query, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var (exists, snapshot) = await applicationRepository.GetMyApplicationCvSnapshotAsync(query.ApplicationId, userId, cancellationToken);
        if (!exists)
            throw new AppException(ErrorCode.ApplicationNotFound);
        if (string.IsNullOrWhiteSpace(snapshot))
            throw new AppException(ErrorCode.ApplicationCvSnapshotNotFound);

        var access = await storage.CreateReadAccessAsync(snapshot, userId, query.Download, cancellationToken);
        return Result<ApplicationCvAccessDto>.Success(new ApplicationCvAccessDto(access.Url, access.ExpiresAtUtc));
    }
}
