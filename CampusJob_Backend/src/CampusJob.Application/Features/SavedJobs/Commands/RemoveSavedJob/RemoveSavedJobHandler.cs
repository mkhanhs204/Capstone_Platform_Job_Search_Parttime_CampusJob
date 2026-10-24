using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.SavedJobs.Commands.RemoveSavedJob;

public record RemoveSavedJobCommand(long JobId);

public class RemoveSavedJobHandler
{
    private readonly ISavedJobRepository _savedJobRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public RemoveSavedJobHandler(
        ISavedJobRepository savedJobRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _savedJobRepository = savedJobRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> HandleAsync(RemoveSavedJobCommand command, CancellationToken cancellationToken = default)
    {
        var jobSeekerId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(jobSeekerId))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        var record = await _savedJobRepository.GetAsync(command.JobId, jobSeekerId, cancellationToken);
        if (record is null)
            throw new AppException(ErrorCode.SavedJobNotFound);

        await _savedJobRepository.DeleteAsync(record, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<string>.Success("Job removed from saved list.");
    }
}
