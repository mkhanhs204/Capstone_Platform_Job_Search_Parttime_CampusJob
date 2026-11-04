using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Applications;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Commands.ReportCandidateNoShow
{
    public class ReportCandidateNoShowHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IJobRepository _jobRepository;
        private readonly IApplicationRepository _applicationRepository;
        private readonly IUnitOfWork _unitOfWork;
        public ReportCandidateNoShowHandler(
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

        public async Task<Result<CandidateDecisionResultDto>> HandleAsync(
            ReportCandidateNoShowCommand command,
            CancellationToken cancellationToken = default)
        {
            var recruiterId = _currentUser.UserId;
            if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
                throw new AppException(ErrorCode.AuthenticationRequired);

            if (string.IsNullOrWhiteSpace(command.Reason))
                throw new AppException(ErrorCode.NoShowReasonRequired);

            var normalizedReason = command.Reason.Trim();
            if (normalizedReason.Length > 500)
                throw new AppException(ErrorCode.NoShowReasonTooLong);

            var job = await _jobRepository.GetByIdAsync(command.JobId, cancellationToken);
            if (job is null)
                throw new AppException(ErrorCode.JobNotFound);
            if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
                throw new AppException(ErrorCode.JobForbidden);

            var application = await _applicationRepository.GetApplicationWithShiftAsync(
                command.JobId, command.ApplicationId, cancellationToken);
            if (application is null)
                throw new AppException(ErrorCode.ApplicationNotFound);
            if (application.Status != ApplicationStatus.Confirmed)
                throw new AppException(ErrorCode.ApplicationInvalidStateTransition);

            var shift = application.JobTimeSlot
                ?? throw new AppException(ErrorCode.JobShiftNotFound);
            var nowUtc = DateTime.UtcNow;
            var shiftStartUtc = VietnamTimeHelper.GetShiftStartUtc(shift);
            if (nowUtc < shiftStartUtc)
                throw new AppException(ErrorCode.ShiftNotStartedCannotMarkOutcome);

            var previousStatus = application.Status;
            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                ApplicationTransitions.Apply(application, ApplicationStatus.NoShow, nowUtc);
                application.StatusReason = "CANDIDATE_NO_SHOW";
                application.UpdatedAtUtc = nowUtc;

                await _applicationRepository.UpdateAsync(application, cancellationToken);

                var history = new ApplicationStatusHistory
                {
                    ApplicationId = application.Id,
                    ActorUserId = recruiterId,
                    OldStatus = "CONFIRMED",
                    NewStatus = "NO_SHOW",
                    ReasonCode = "CANDIDATE_NO_SHOW",
                    Details = normalizedReason,
                    CreatedAtUtc = nowUtc
                };
                await _applicationRepository.AddStatusHistoryAsync(history, cancellationToken);

                var notification = new Notification
                {
                    UserId = application.JobSeekerId,
                    NotificationType = "APPLICATION_NO_SHOW",
                    Title = "Ghi nhận vắng mặt ca làm việc (No-Show)",
                    Content = $"Nhà tuyển dụng đã báo cáo bạn vắng mặt không phép trong ca làm việc '{job.Title}' (Ngày {shift.WorkDate:yyyy-MM-dd}). Lý do: {normalizedReason}",
                    IsRead = false,
                    CreatedAtUtc = nowUtc
                };
                var outbox = new NotificationOutbox
                {
                    EventKey = $"APP_STATUS:{application.Id}:NO_SHOW",
                    EventType = "APPLICATION_NO_SHOW",
                    RecipientUserId = application.JobSeekerId,
                    ApplicationId = application.Id,
                    Payload = JsonSerializer.Serialize(new
                    {
                        applicationId = application.Id,
                        jobId = job.Id,
                        jobTimeSlotId = shift.Id,
                        newStatus = "NO_SHOW"
                    }),
                    DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                    CreatedAtUtc = nowUtc
                };
                await _applicationRepository.AddNotificationWithOutboxAsync(notification, outbox, cancellationToken);
                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                var (confirmedCount, activeOfferedCount, availableVacancies) = shift.GetCapacityStats(nowUtc);
                return Result<CandidateDecisionResultDto>.Success(new CandidateDecisionResultDto
                {
                    ApplicationId = application.Id,
                    JobId = job.Id,
                    JobTimeSlotId = shift.Id,
                    JobSeekerId = application.JobSeekerId,
                    PreviousStatus = previousStatus,
                    CurrentStatus = application.Status,
                    StatusReason = application.StatusReason,
                    UpdatedAtUtc = application.UpdatedAtUtc,
                    ShiftVacancies = shift.Vacancies,
                    ShiftConfirmedCount = confirmedCount,
                    ShiftActiveOfferedCount = activeOfferedCount,
                    ShiftAvailableVacancies = availableVacancies,
                    Message = "Candidate no-show has been recorded."
                });
            }
            catch
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                throw;
            }
        }
    }
}
