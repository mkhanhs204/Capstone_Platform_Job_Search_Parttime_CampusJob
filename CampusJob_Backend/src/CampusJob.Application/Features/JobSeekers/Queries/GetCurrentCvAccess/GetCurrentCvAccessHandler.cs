using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;

namespace CampusJob.Application.Features.JobSeekers.Queries.GetCurrentCvAccess;

public class GetCurrentCvAccessHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerCvRepository _cvRepository;
    private readonly IProtectedDocumentStorage _storage;

    public GetCurrentCvAccessHandler(
        ICurrentUser currentUser, IJobSeekerCvRepository cvRepository, IProtectedDocumentStorage storage)
    {
        _currentUser = currentUser;
        _cvRepository = cvRepository;
        _storage = storage;
    }

    public async Task<Result<CvAccessDto>> HandleAsync(
        GetCurrentCvAccessQuery query, CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var profile = await _cvRepository.GetForReadAsync(userId, cancellationToken);
        if (profile is null)
            throw new AppException(ErrorCode.JobSeekerNotFound);

        var cv = profile.JobSeekerCv;
        if (cv is null)
            throw new AppException(ErrorCode.CvNotFound);

        var access = await _storage.CreateReadAccessAsync(cv.FileUrl, userId, query.Download, cancellationToken);
        return Result<CvAccessDto>.Success(new CvAccessDto(access.Url, access.ExpiresAtUtc));
    }
}
