using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;

namespace CampusJob.Application.Features.JobSeekers.Commands.UpdateSelfIntroduction;

public class UpdateSelfIntroductionHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly UpdateSelfIntroductionValidator _validator;

    public UpdateSelfIntroductionHandler(
        ICurrentUser currentUser,
        IJobSeekerRepository jobSeekerRepository,
        IUnitOfWork unitOfWork,
        UpdateSelfIntroductionValidator validator)
    {
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Result<SelfIntroductionDto>> HandleAsync(
        UpdateSelfIntroductionCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new UnauthorizedAccessException("An authenticated user is required.");

        _validator.Validate(command);

        var jobSeeker = await _jobSeekerRepository.GetForUpdateAsync(userId, cancellationToken);
        if (jobSeeker == null)
            throw new NotFoundException("JobSeeker", userId);

        jobSeeker.UpdateSelfIntroduction(command.SelfIntroduction);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<SelfIntroductionDto>.Success(
            new SelfIntroductionDto(jobSeeker.SelfIntroduction));
    }
}
