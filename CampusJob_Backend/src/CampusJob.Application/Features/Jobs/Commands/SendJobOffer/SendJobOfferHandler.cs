using System.Text.Json;
using CampusJob.Application.Features.Notifications;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Applications;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Offers;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.Jobs.Commands.SendJobOffer;

public class SendJobOfferHandler(ICurrentUser currentUser, IJobRepository jobs, IApplicationRepository applications,
    IUnitOfWork unitOfWork, IClock? clock = null, ILogger<SendJobOfferHandler>? logger = null)
{
    public async Task<Result<CandidateDecisionResultDto>> HandleAsync(SendJobOfferCommand command, CancellationToken cancellationToken = default)
    {
        var recruiter = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiter)) throw new AppException(ErrorCode.AuthenticationRequired);
        JobPostingValidationRules.EnsurePositiveJobAndApplicationId(command.JobId, command.ApplicationId);
        var job = await jobs.GetByIdAsync(command.JobId, cancellationToken);
        if (job is null) throw new AppException(ErrorCode.JobNotFound);
        if (!string.Equals(job.RecruiterId, recruiter, StringComparison.OrdinalIgnoreCase)) throw new AppException(ErrorCode.JobForbidden);
        var initial = await applications.GetApplicationWithShiftAsync(command.JobId, command.ApplicationId, cancellationToken);
        if (initial is null) throw new AppException(ErrorCode.ApplicationNotFound);
        if (initial.Status != ApplicationStatus.Pending) throw new AppException(ErrorCode.ApplicationInvalidStateTransition);

        if (job.JobType == JobType.SpecificShift && initial.JobTimeSlot is null) throw new AppException(ErrorCode.JobShiftNotFound);
        await unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
        try
        {
            var snapshot = await applications.GetOfferMutationSnapshotAsync(initial.JobSeekerId, initial.Id, cancellationToken);
            var application = snapshot.Applications.SingleOrDefault(item => item.Id == command.ApplicationId && item.JobId == command.JobId)
                ?? throw new AppException(ErrorCode.ApplicationNotFound);
            job = application.Job;
            if (!string.Equals(job.RecruiterId, recruiter, StringComparison.OrdinalIgnoreCase)) throw new AppException(ErrorCode.JobForbidden);
            if (application.Status != ApplicationStatus.Pending) throw new AppException(ErrorCode.ApplicationInvalidStateTransition);
            // MySQL DATETIME(0) may round fractional seconds into the future.
            // Persist both offer timestamps at the supported precision so immediate GET/confirm is valid.
            var eventTime = clock?.UtcNow ?? DateTime.UtcNow;
            var now = DateTime.SpecifyKind(eventTime.AddTicks(-(eventTime.Ticks % TimeSpan.TicksPerSecond)), DateTimeKind.Utc);
            var shift = application.JobTimeSlot;
            var deadline = OfferDeadlinePolicy.GetMaximumDeadlineUtc(application, now)
                ?? throw new AppException(ErrorCode.ShiftAlreadyStartedCannotOffer);
            if (!JobPublicationRules.CanSendOffer(job, now)) throw new AppException(ErrorCode.JobNoLongerAcceptingOffers);
            if (snapshot.Applications.Any(item => item.Status == ApplicationStatus.Confirmed && OfferImpactCalculator.Overlaps(application, item)))
                throw new AppException(ErrorCode.ApplicationConfirmedShiftConflict);
            if (snapshot.Capacity(application, now).Available <= 0) throw new AppException(ErrorCode.ShiftVacanciesFull);

            ApplicationTransitions.Apply(application, ApplicationStatus.Offered, now);
            application.OfferedAtUtc = now;
            application.OfferExpiresAtUtc = deadline;
            application.StatusReason = "RECRUITER_SENT_OFFER";
            await applications.UpdateAsync(application, cancellationToken);
            await applications.AddStatusHistoryAsync(new ApplicationStatusHistory
            {
                ApplicationId = application.Id, ActorUserId = recruiter, OldStatus = "PENDING", NewStatus = "OFFERED",
                ReasonCode = "RECRUITER_SENT_OFFER", Details = "Job offer issued; one vacancy reserved until response or deadline (UTC).", CreatedAtUtc = now
            }, cancellationToken);
            await applications.AddNotificationWithOutboxAsync(new Notification
            {
                UserId = application.JobSeekerId, NotificationType = "JOB_OFFER_RECEIVED",
                Title = "Bạn có lời mời nhận việc mới", Content = $"Bạn nhận được lời mời nhận việc cho công việc '{job.Title}'.", CreatedAtUtc = now
            }, new NotificationOutbox
            {
                EventKey = $"APP_STATUS:{application.Id}:OFFERED", EventType = "APPLICATION_OFFERED",
                RecipientUserId = application.JobSeekerId, ApplicationId = application.Id,
                Payload = JsonSerializer.Serialize(new { applicationId = application.Id, jobId = job.Id,
                    targetUrl = ApplicationNotificationLinks.Offer(application.Id),
                    jobTimeSlotId = application.JobTimeSlotId, jobRecurringShiftId = application.JobRecurringShiftId, newStatus = "OFFERED", offerExpiresAtUtc = application.OfferExpiresAtUtc }),
                DeliveryStatus = NotificationOutboxDeliveryStatus.Pending, CreatedAtUtc = now
            }, cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            var capacity = snapshot.Capacity(application, now);
            return Result<CandidateDecisionResultDto>.Success(new CandidateDecisionResultDto
            {
                ApplicationId = application.Id, JobId = job.Id, JobTimeSlotId = application.JobTimeSlotId, JobRecurringShiftId = application.JobRecurringShiftId, JobSeekerId = application.JobSeekerId,
                PreviousStatus = ApplicationStatus.Pending, CurrentStatus = application.Status, StatusReason = application.StatusReason,
                OfferedAtUtc = application.OfferedAtUtc, OfferExpiresAtUtc = application.OfferExpiresAtUtc, UpdatedAtUtc = application.UpdatedAtUtc,
                ShiftVacancies = application.JobRecurringShift?.Vacancies ?? shift?.Vacancies ?? job.Vacancies, ShiftConfirmedCount = capacity.Confirmed, ShiftActiveOfferedCount = capacity.Offered,
                ShiftAvailableVacancies = capacity.Available,
                Message = "Job offer sent successfully. One shift vacancy is temporarily reserved until the offer expires or is answered."
            });
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await unitOfWork.RollbackTransactionAsync(recovery.Token); }
            catch (Exception error) { logger?.LogError(error, "Send offer rollback failed."); }
            throw;
        }
    }
}
