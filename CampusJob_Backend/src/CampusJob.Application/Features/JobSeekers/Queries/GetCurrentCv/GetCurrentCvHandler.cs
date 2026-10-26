using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;

namespace CampusJob.Application.Features.JobSeekers.Queries.GetCurrentCv;

public class GetCurrentCvHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerCvRepository _cvRepository;

    public GetCurrentCvHandler(ICurrentUser currentUser, IJobSeekerCvRepository cvRepository)
    {
        _currentUser = currentUser;
        _cvRepository = cvRepository;
    }

    public async Task<Result<CurrentCvDto>> HandleAsync(
        GetCurrentCvQuery query, CancellationToken cancellationToken = default)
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

        return Result<CurrentCvDto>.Success(new CurrentCvDto(cv.Id, cv.OriginalFileName, cv.UploadedAtUtc));
    }
}
