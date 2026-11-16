using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Applications;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Commands.RejectCandidate
{
    public class RejectCandidateHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IJobRepository _jobRepository;
        private readonly IApplicationRepository _applicationRepository;
        private readonly IUnitOfWork _unitOfWork;
        public RejectCandidateHandler(
            ICurrentUser currentUser,
            IJobRepository jobRepository,
            IApplicationRepository applicationRepository,
            IUnitOfWork unitOfWork)
        {
            _currentUser = currentUser;
            _jobRepository = jobRepository;
            _applicationRepository = applicationRepository;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<CandidateDecisionResultDto>>HandleAsync(RejectCandidateCommand command, CancellationToken cancellationToken = default)
        {
            var recruiterId = _currentUser.UserId;
            if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
                throw new AppException(ErrorCode.AuthenticationRequired);

            JobPostingValidationRules.EnsurePositiveJobAndApplicationId(command.JobId, command.ApplicationId);

            var normalizedReason = string.IsNullOrWhiteSpace(command.Reason) ? null : command.Reason.Trim();
            if (normalizedReason is { Length: > 500 })
                throw new AppException(ErrorCode.RejectionReasonTooLong);

            var job = await _jobRepository.GetByIdAsync(command.JobId, cancellationToken);
            if (job is null)
                throw new AppException(ErrorCode.JobNotFound);

            if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
                throw new AppException(ErrorCode.JobForbidden);
            var application = await _applicationRepository.GetApplicationWithShiftAsync(
                command.JobId, command.ApplicationId, cancellationToken);
            if (application is null)
                throw new AppException(ErrorCode.ApplicationNotFound);

            if (application.Status != ApplicationStatus.Pending)
                throw new AppException(ErrorCode.ApplicationInvalidStateTransition);


            if (job.JobType == JobType.SpecificShift && application.JobTimeSlot is null) throw new AppException(ErrorCode.JobShiftNotFound);
            await _unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
            try
            {
                var snapshot = await _applicationRepository.GetOfferMutationSnapshotAsync(application.JobSeekerId, application.Id, cancellationToken);
                application = snapshot.Applications.SingleOrDefault(item => item.Id == command.ApplicationId && item.JobId == command.JobId)
                    ?? throw new AppException(ErrorCode.ApplicationNotFound);
                if (application.Status != ApplicationStatus.Pending) throw new AppException(ErrorCode.ApplicationInvalidStateTransition);
                job = application.Job;
                if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase)) throw new AppException(ErrorCode.JobForbidden);
                var shift = application.JobTimeSlot;
                if (job.JobType == JobType.SpecificShift && shift is null) throw new AppException(ErrorCode.JobShiftNotFound);
                var nowUtc = DateTime.UtcNow;
                var previousStatus = application.Status;
                ApplicationTransitions.Apply(application, ApplicationStatus.Rejected, nowUtc);
                application.RespondedAtUtc = nowUtc;
                application.StatusReason = "RECRUITER_REJECTED";
                application.UpdatedAtUtc = nowUtc;
                await _applicationRepository.UpdateAsync(application, cancellationToken);
                var history = new ApplicationStatusHistory
                {
                    ApplicationId = application.Id,
                    ActorUserId = recruiterId,
                    OldStatus = "PENDING",
                    NewStatus = "REJECTED",
                    ReasonCode = "RECRUITER_REJECTED",
                    Details = normalizedReason ?? "Rejected by recruiter.",
                    CreatedAtUtc = nowUtc
                };
                await _applicationRepository.AddStatusHistoryAsync(history, cancellationToken);
                var notification = new Notification
                {
                    UserId = application.JobSeekerId,
                    NotificationType = "APPLICATION_REJECTED",
                    Title = "Cập nhật kết quả ứng tuyển",
                    Content = $"Rất tiếc, hồ sơ ứng tuyển của bạn cho công việc '{job.Title}' đã được cập nhật chưa phù hợp trong đợt tuyển này.",
                    IsRead = false,
                    CreatedAtUtc = nowUtc
                };
                var outbox = new NotificationOutbox
                {
                    EventKey = $"APP_STATUS:{application.Id}:REJECTED",
                    EventType = "APPLICATION_REJECTED",
                    RecipientUserId = application.JobSeekerId,
                    ApplicationId = application.Id,
                    Payload = JsonSerializer.Serialize(new
                    {
                        applicationId = application.Id,
                        jobId = job.Id,
                        jobTimeSlotId = application.JobTimeSlotId,
                        jobRecurringShiftId = application.JobRecurringShiftId,
                        newStatus = "REJECTED"
                    }),
                    DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                    CreatedAtUtc = nowUtc
                };
                await _applicationRepository.AddNotificationWithOutboxAsync(notification, outbox, cancellationToken);
                var (confirmedCount, activeOfferedCount, availableVacancies) = snapshot.Capacity(application, nowUtc, validateTerms: false);
                await _unitOfWork.CommitTransactionAsync(cancellationToken);
                return Result<CandidateDecisionResultDto>.Success(new CandidateDecisionResultDto
                {
                    ApplicationId = application.Id,
                    JobId = job.Id,
                    JobTimeSlotId = application.JobTimeSlotId, JobRecurringShiftId = application.JobRecurringShiftId,
                    JobSeekerId = application.JobSeekerId,
                    PreviousStatus = previousStatus,
                    CurrentStatus = application.Status,
                    StatusReason = application.StatusReason,
                    UpdatedAtUtc = application.UpdatedAtUtc,
                    ShiftVacancies = application.JobRecurringShift?.Vacancies ?? shift?.Vacancies ?? job.Vacancies,
                    ShiftConfirmedCount = confirmedCount,
                    ShiftActiveOfferedCount = activeOfferedCount,
                    ShiftAvailableVacancies = availableVacancies,
                    Message = "Candidate application has been rejected."
                });
            }
            catch
            {
                using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await _unitOfWork.RollbackTransactionAsync(recovery.Token);
                throw;
            }
        }
    }
}
