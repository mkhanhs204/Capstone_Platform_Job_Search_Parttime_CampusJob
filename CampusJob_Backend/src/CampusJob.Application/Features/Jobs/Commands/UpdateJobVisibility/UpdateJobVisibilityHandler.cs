using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobVisibility
{
    public class UpdateJobVisibilityHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IJobRepository _jobRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IClock? _clock;
        public UpdateJobVisibilityHandler(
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

        public async Task<Result<JobVisibilityResultDto>>HandleAsync(UpdateJobVisibilityCommand command, CancellationToken cancellationToken = default)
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

            // Chan viec tu mo an (IsHidden = false) neu tin bi tu choi boi AI hoac MANAGER
            if (!command.IsHidden && (job.AiModerationStatus == JobAiModerationStatus.Rejected ||
             job.ManagerModerationStatus == JobManagerModerationStatus.Rejected))
            {
                throw new AppException(ErrorCode.CannotUnhideRejectedJob);
            }

            // Chi cho phep an/hien tin dang OPEN, chua het han va khong dang cho duyet/can sua/bi tu choi
            var nowUtc = _clock?.UtcNow ?? DateTime.UtcNow;
            var isUnapprovedFlagged = job.AiModerationStatus == JobAiModerationStatus.Flagged
                && job.ManagerModerationStatus != JobManagerModerationStatus.Approved;
            if (job.Status != JobStatus.Open
                || JobExpirationRules.IsExpired(job, nowUtc)
                || isUnapprovedFlagged
                || job.ManagerModerationStatus is JobManagerModerationStatus.Pending
                    or JobManagerModerationStatus.ChangesRequested
                    or JobManagerModerationStatus.Rejected
                || job.AiModerationStatus is JobAiModerationStatus.Pending
                    or JobAiModerationStatus.Rejected)
            {
                throw new AppException(ErrorCode.JobStatusNotEditable);
            }

            if (job.IsHidden != command.IsHidden)
            {
                job.IsHidden = command.IsHidden;
                await _jobRepository.UpdateAsync(job, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }

            var message = job.IsHidden
            ? "Job posting is now hidden from public discovery and will not accept new applications."
            : "Job posting visibility has been restored.";
            return Result<JobVisibilityResultDto>.Success(new JobVisibilityResultDto(
                job.Id,
                job.Status,
                job.IsHidden,
                message));
        }
    }
}
