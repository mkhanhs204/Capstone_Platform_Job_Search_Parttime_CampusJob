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
    private readonly IClock? _clock;

    public CloseJobPostingHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IUnitOfWork unitOfWork,
        IClock? clock = null)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<Result<CloseJobPostingResultDto>> HandleAsync(CloseJobPostingCommand command, CancellationToken cancellationToken = default)
    {
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        JobPostingValidationRules.EnsurePositiveJobId(command.JobId);

        var job = await _jobRepository.GetByIdAsync(command.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.JobForbidden);

        var nowUtc = _clock?.UtcNow ?? DateTime.UtcNow;

        if (job.Status != JobStatus.Open
            || JobExpirationRules.IsExpired(job, nowUtc))
        {
            throw new AppException(ErrorCode.OnlyOpenJobCanBeClosed);
        }

        // Chan dong tin khi tin dang bi tam giu kiem duyet hoac yeu cau chinh sua / bi tu choi
        if (job.ManagerModerationStatus == JobManagerModerationStatus.ChangesRequested ||
            job.ManagerModerationStatus == JobManagerModerationStatus.Pending ||
            job.ManagerModerationStatus == JobManagerModerationStatus.Rejected ||
            job.AiModerationStatus == JobAiModerationStatus.Pending ||
            job.AiModerationStatus == JobAiModerationStatus.Rejected)
        {
            throw new AppException(ErrorCode.CannotCloseModeratedJob);
        }

        await _unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
        try
        {
            if (await _jobRepository.HasActiveOffersForJobForUpdateAsync(job.Id, nowUtc, cancellationToken))
                throw new AppException(ErrorCode.CannotCloseJobWithActiveOffers);

            job.Status = JobStatus.Closed;
            job.IsHidden = false;
            await _jobRepository.UpdateAsync(job, cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await _unitOfWork.RollbackTransactionAsync(recovery.Token); }
            catch { }
            throw;
        }

        return Result<CloseJobPostingResultDto>.Success(new CloseJobPostingResultDto(
            job.Id,
            job.Status,
            "Job posting has been closed successfully."));
    }
}
