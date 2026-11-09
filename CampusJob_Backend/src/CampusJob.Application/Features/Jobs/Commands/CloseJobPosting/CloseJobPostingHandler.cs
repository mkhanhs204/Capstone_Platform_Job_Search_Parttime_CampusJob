using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.CloseJobPosting;

public class CloseJobPostingHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;
    private readonly IUnitOfWork _unitOfWork;

    public CloseJobPostingHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<CloseJobPostingResultDto>> HandleAsync(CloseJobPostingCommand command, CancellationToken cancellationToken = default)
    {
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var job = await _jobRepository.GetByIdAsync(command.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.Ordinal))
            throw new AppException(ErrorCode.JobForbidden);

        if (job.Status != JobStatus.Open)
        {
            throw new AppException(ErrorCode.OnlyOpenJobCanBeClosed);
        }

        // Chan dong tin khi tin dang bi tam giu kiem duyet hoac yeu cau chinh sua
        if (job.ManagerModerationStatus == JobManagerModerationStatus.ChangesRequested ||
            job.ManagerModerationStatus == JobManagerModerationStatus.Pending ||
            job.ManagerModerationStatus == JobManagerModerationStatus.Rejected)
        {
            throw new AppException(ErrorCode.CannotCloseModeratedJob);
        }

        job.Status = JobStatus.Closed;
        await _jobRepository.UpdateAsync(job, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<CloseJobPostingResultDto>.Success(new CloseJobPostingResultDto(
            job.Id, 
            job.Status,
            "Job posting has been closed successfully."));
    }
}
