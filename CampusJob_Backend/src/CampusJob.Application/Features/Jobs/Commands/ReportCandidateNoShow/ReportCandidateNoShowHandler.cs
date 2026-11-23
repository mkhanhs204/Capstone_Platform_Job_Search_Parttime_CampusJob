using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Applications;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Jobs.Commands.AutoCompleteOverdueApplications;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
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

            JobPostingValidationRules.EnsurePositiveJobAndApplicationId(command.JobId, command.ApplicationId);

            if (string.IsNullOrWhiteSpace(command.Reason))
                throw new AppException(ErrorCode.NoShowReasonRequired);

            var normalizedReason = command.Reason.Trim();
            if (normalizedReason.Length < 5)
                throw new AppException(ErrorCode.NoShowReasonTooShort);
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

            var nowUtc = DateTime.UtcNow;
            var recurringShift = application.JobRecurringShift;
            var timeSlot = application.JobTimeSlot;
            DateTime shiftStartUtc;
            DateTime graceEndUtc;
            string shiftDesc;
            int vacancies;
            var isProjectDeadline = job.JobType == JobType.ProjectDeadline;

            if (isProjectDeadline)
            {
                var deadlineUtc = ApplicationWorkMapping.AsUtc(job.Deadline)
                    ?? throw new AppException(ErrorCode.JobShiftNotFound);
                shiftStartUtc = deadlineUtc;
                graceEndUtc = deadlineUtc.Add(ApplicationAutoCompletionPolicy.GracePeriod);
                shiftDesc = $"Hạn chót {deadlineUtc:yyyy-MM-dd HH:mm} UTC";
                vacancies = job.Vacancies;
            }
            else if (recurringShift != null)
            {
                var schedule = VietnamTimeHelper.GetRecurringShiftWindowUtc(recurringShift)
                    ?? throw new AppException(ErrorCode.JobShiftNotFound);
                shiftStartUtc = schedule.StartUtc;
                graceEndUtc = schedule.EndUtc.Add(ApplicationAutoCompletionPolicy.GracePeriod);
                shiftDesc = $"Nhóm ca: {recurringShift.ShiftName}";
                vacancies = recurringShift.Vacancies;
            }
            else if (timeSlot != null)
            {
                shiftStartUtc = VietnamTimeHelper.GetShiftStartUtc(timeSlot);
                graceEndUtc = VietnamTimeHelper.GetShiftEndUtc(timeSlot).Add(ApplicationAutoCompletionPolicy.GracePeriod);
                shiftDesc = $"Ngày {timeSlot.WorkDate:yyyy-MM-dd}";
                vacancies = timeSlot.Vacancies;
            }
            else
            {
                throw new AppException(ErrorCode.JobShiftNotFound);
            }

            if (nowUtc < shiftStartUtc)
                throw new AppException(ErrorCode.ShiftNotStartedCannotMarkOutcome);
            if (nowUtc > graceEndUtc)
                throw new AppException(ErrorCode.OutcomeGracePeriodExpired);

            var previousStatus = application.Status;
            await _unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
            try
            {
                var snapshot = await _applicationRepository.GetOfferMutationSnapshotAsync(application.JobSeekerId, application.Id, cancellationToken);
                application = snapshot.Applications.SingleOrDefault(a => a.Id == command.ApplicationId && a.JobId == command.JobId)
                    ?? throw new AppException(ErrorCode.ApplicationNotFound);
                if (application.Status != ApplicationStatus.Confirmed)
                    throw new AppException(ErrorCode.ApplicationInvalidStateTransition);
                job = application.Job ?? job;
                if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
                    throw new AppException(ErrorCode.JobForbidden);
                nowUtc = DateTime.UtcNow;
                if (nowUtc > graceEndUtc)
                    throw new AppException(ErrorCode.OutcomeGracePeriodExpired);
                previousStatus = application.Status;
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

                var notificationTitle = isProjectDeadline
                    ? "Ghi nhận không bàn giao dự án"
                    : "Ghi nhận vắng mặt ca làm việc (No-Show)";
                var notificationContent = isProjectDeadline
                    ? $"Nhà tuyển dụng đã ghi nhận bạn chưa bàn giao sản phẩm đúng hạn cho dự án '{job.Title}'. Lý do: {normalizedReason}"
                    : $"Nhà tuyển dụng đã báo cáo bạn vắng mặt không phép trong ca làm việc '{job.Title}' ({shiftDesc}). Lý do: {normalizedReason}";

                var notification = new Notification
                {
                    UserId = application.JobSeekerId,
                    NotificationType = "APPLICATION_NO_SHOW",
                    Title = notificationTitle,
                    Content = notificationContent,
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
                        jobType = job.JobType.ToString(),
                        jobTimeSlotId = application.JobTimeSlotId,
                        jobRecurringShiftId = application.JobRecurringShiftId,
                        newStatus = "NO_SHOW"
                    }),
                    DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                    CreatedAtUtc = nowUtc
                };
                await _applicationRepository.AddNotificationWithOutboxAsync(notification, outbox, cancellationToken);
                await _unitOfWork.CommitTransactionAsync(cancellationToken);

                var (confirmedCount, activeOfferedCount, availableVacancies) =
                    snapshot.Capacity(application, nowUtc, false);

                return Result<CandidateDecisionResultDto>.Success(new CandidateDecisionResultDto
                {
                    ApplicationId = application.Id,
                    JobId = job.Id,
                    JobTimeSlotId = application.JobTimeSlotId,
                    JobRecurringShiftId = application.JobRecurringShiftId,
                    RecurringShiftName = application.JobRecurringShift?.ShiftName,
                    JobSeekerId = application.JobSeekerId,
                    PreviousStatus = previousStatus,
                    CurrentStatus = application.Status,
                    StatusReason = application.StatusReason,
                    UpdatedAtUtc = application.UpdatedAtUtc,
                    ShiftVacancies = vacancies,
                    ShiftConfirmedCount = confirmedCount,
                    ShiftActiveOfferedCount = activeOfferedCount,
                    ShiftAvailableVacancies = availableVacancies,
                    Message = "Candidate no-show has been recorded."
                });
            }
            catch
            {
                using var rollbackCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await _unitOfWork.RollbackTransactionAsync(rollbackCts.Token);
                throw;
            }
        }
    }
}
