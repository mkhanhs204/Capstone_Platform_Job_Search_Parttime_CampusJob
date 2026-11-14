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

namespace CampusJob.Application.Features.Jobs.Commands.ConfirmJobCompletion
{
    public class ConfirmJobCompletionHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IJobRepository _jobRepository;
        private readonly IApplicationRepository _applicationRepository;
        private readonly IUnitOfWork _unitOfWork;
        public ConfirmJobCompletionHandler(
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
        ConfirmJobCompletionCommand command,
        CancellationToken cancellationToken = default)
        {
            var recruiterId = _currentUser.UserId;
            if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
                throw new AppException(ErrorCode.AuthenticationRequired);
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
            DateTime shiftEndUtc;
            string shiftDesc;
            int vacancies;
            int confirmedCount;
            int activeOfferedCount;
            int availableVacancies;

            if (application.JobRecurringShift != null)
            {
                var rec = application.JobRecurringShift;
                var schedule = VietnamTimeHelper.GetRecurringShiftWindowUtc(rec)
                    ?? throw new AppException(ErrorCode.JobShiftNotFound);
                shiftEndUtc = schedule.EndUtc;
                shiftDesc = $"Nhóm ca: {rec.ShiftName}";
                vacancies = rec.Vacancies;
                var stats = rec.GetCapacityStats(nowUtc);
                confirmedCount = stats.ConfirmedCount;
                activeOfferedCount = stats.ActiveOfferedCount;
                availableVacancies = stats.AvailableVacancies;
            }
            else if (application.JobTimeSlot != null)
            {
                var s = application.JobTimeSlot;
                shiftEndUtc = VietnamTimeHelper.GetShiftEndUtc(s);
                shiftDesc = $"Ngày {s.WorkDate:yyyy-MM-dd}";
                vacancies = s.Vacancies;
                var stats = s.GetCapacityStats(nowUtc);
                confirmedCount = stats.ConfirmedCount;
                activeOfferedCount = stats.ActiveOfferedCount;
                availableVacancies = stats.AvailableVacancies;
            }
            else if (job.JobType == JobType.ProjectDeadline)
            {
                shiftEndUtc = DateTime.MinValue;
                shiftDesc = "Dự án";
                vacancies = job.Vacancies;
                var confirmed = job.Applications.Count(a => a.Status == ApplicationStatus.Confirmed || a.Status == ApplicationStatus.Completed);
                var offered = job.Applications.Count(a => a.Status == ApplicationStatus.Offered && (!a.OfferExpiresAtUtc.HasValue || a.OfferExpiresAtUtc.Value > nowUtc));
                confirmedCount = confirmed;
                activeOfferedCount = offered;
                availableVacancies = Math.Max(0, vacancies - (confirmed + offered));
            }
            else
            {
                throw new AppException(ErrorCode.JobShiftNotFound);
            }

            if (nowUtc < shiftEndUtc)
                throw new AppException(ErrorCode.ShiftNotEndedCannotComplete);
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
                previousStatus = application.Status;
                ApplicationTransitions.Apply(application, ApplicationStatus.Completed, nowUtc);
                application.CompletedAtUtc = nowUtc;
                application.StatusReason = "SHIFT_COMPLETED";
                application.UpdatedAtUtc = nowUtc;
                await _applicationRepository.UpdateAsync(application, cancellationToken);
                var history = new ApplicationStatusHistory
                {
                    ApplicationId = application.Id,
                    ActorUserId = recruiterId,
                    OldStatus = "CONFIRMED",
                    NewStatus = "COMPLETED",
                    ReasonCode = "SHIFT_COMPLETED",
                    Details = "Recruiter confirmed that the candidate completed the scheduled work shift.",
                    CreatedAtUtc = nowUtc
                };
                await _applicationRepository.AddStatusHistoryAsync(history, cancellationToken);
                var notification = new Notification
                {
                    UserId = application.JobSeekerId,
                    NotificationType = "SHIFT_COMPLETED",
                    Title = "Xác nhận hoàn thành ca làm việc",
                    Content = $"Nhà tuyển dụng đã xác nhận bạn hoàn thành ca làm việc cho công việc '{job.Title}' ({shiftDesc}).",
                    IsRead = false,
                    CreatedAtUtc = nowUtc
                };
                var outbox = new NotificationOutbox
                {
                    EventKey = $"APP_STATUS:{application.Id}:COMPLETED",
                    EventType = "APPLICATION_COMPLETED",
                    RecipientUserId = application.JobSeekerId,
                    ApplicationId = application.Id,
                    Payload = JsonSerializer.Serialize(new
                    {
                        applicationId = application.Id,
                        jobId = job.Id,
                        jobTimeSlotId = application.JobTimeSlotId,
                        jobRecurringShiftId = application.JobRecurringShiftId,
                        newStatus = "COMPLETED",
                        completedAtUtc = nowUtc
                    }),
                    DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                    CreatedAtUtc = nowUtc
                };
                await _applicationRepository.AddNotificationWithOutboxAsync(notification, outbox, cancellationToken);
                (confirmedCount, activeOfferedCount, availableVacancies) = snapshot.Capacity(application, nowUtc, false);
                await _unitOfWork.CommitTransactionAsync(cancellationToken);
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
                    CompletedAtUtc = application.CompletedAtUtc,
                    UpdatedAtUtc = application.UpdatedAtUtc,
                    ShiftVacancies = vacancies,
                    ShiftConfirmedCount = confirmedCount,
                    ShiftActiveOfferedCount = activeOfferedCount,
                    ShiftAvailableVacancies = availableVacancies,
                    Message = "Work shift completion confirmed. You can now submit a rating and review for this candidate."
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
