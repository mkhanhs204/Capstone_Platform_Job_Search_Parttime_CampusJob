using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.Schedules.Commands.DeleteSpecificBusyDate;

public class DeleteSpecificBusyDateHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteSpecificBusyDateHandler(
        ICurrentUser currentUser,
        IJobSeekerRepository jobSeekerRepository,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> HandleAsync(
        DeleteSpecificBusyDateCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        if (command == null)
            throw new AppException(ErrorCode.SpecificBusyDateNotFound);

        var existing = await _jobSeekerRepository.GetSpecificBusyDateByIdAsync(
            command.BusyDateId,
            userId,
            cancellationToken);

        if (existing == null)
            throw new AppException(ErrorCode.SpecificBusyDateNotFound);

        _jobSeekerRepository.RemoveSpecificBusyDate(existing);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
