using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;

namespace CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileVisibility;

public class UpdateProfileVisibilityHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly UpdateProfileVisibilityValidator _validator;

    public UpdateProfileVisibilityHandler(
        ICurrentUser currentUser,
        IJobSeekerRepository jobSeekerRepository,
        IUnitOfWork unitOfWork,
        IClock clock,
        UpdateProfileVisibilityValidator validator)
    {
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _validator = validator;
    }

    public async Task<Result<ProfileVisibilityDto>> HandleAsync(
        UpdateProfileVisibilityCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        _validator.Validate(command);

        var jobSeeker = await _jobSeekerRepository.GetForUpdateAsync(userId, cancellationToken);
        if (jobSeeker is null)
            throw new AppException(ErrorCode.JobSeekerNotFound);

        if (jobSeeker.SetProfileVisibility(command.ProfileVisibility!.Value, _clock.UtcNow))
            await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<ProfileVisibilityDto>.Success(
            new ProfileVisibilityDto(jobSeeker.ProfileVisibility, jobSeeker.PublishedAtUtc));
    }
}
