using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Applications.Commands.WithdrawApplication;

public class WithdrawApplicationHandler
{
    private readonly IApplicationRepository _applicationRepository;
    private readonly IUnitOfWork _unitOfWork;

    public WithdrawApplicationHandler(IApplicationRepository applicationRepository, IUnitOfWork unitOfWork)
    {
        _applicationRepository = applicationRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> HandleAsync(WithdrawApplicationCommand command, CancellationToken cancellationToken = default)
    {
        var application = await _applicationRepository.GetByIdAsync(command.ApplicationId, cancellationToken);
        if (application == null)
            throw new NotFoundException("Application", command.ApplicationId);

        if (application.JobSeekerId != command.JobSeekerId)
            return Result.Failure("Unauthorized to withdraw this application.");

        if (application.Status != ApplicationStatus.Pending)
            return Result.Failure("Cannot withdraw an application that is not in pending status.");

        application.ChangeStatus(ApplicationStatus.Withdrawn);
        await _applicationRepository.UpdateAsync(application, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
