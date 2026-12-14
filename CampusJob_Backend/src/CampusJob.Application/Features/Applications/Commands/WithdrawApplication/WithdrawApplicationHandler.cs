using System.Text.Json;
using CampusJob.Application.Features.Notifications;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.Applications.Commands.WithdrawApplication;

public class WithdrawApplicationHandler(
    IApplicationRepository applicationRepository,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IUserRepository userRepository,
    IJobSeekerCvRepository cvRepository,
    IClock clock,
    ILogger<WithdrawApplicationHandler>? logger = null)
{
    public async Task<Result> HandleAsync(WithdrawApplicationCommand command, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);
        var user = await userRepository.GetByIdWithRoleAsync(userId, cancellationToken);
        if (user is null || user.AccountStatus != AccountStatus.Active)
            throw new AppException(ErrorCode.AccountBlockedOrInactive);

        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            // Share the owner-first lock order with apply/CV mutations.
            var profile = await cvRepository.GetForUpdateAsync(userId, cancellationToken);
            if (profile is null) throw new AppException(ErrorCode.JobSeekerNotFound);
            var application = await applicationRepository.GetMyApplicationForUpdateAsync(command.ApplicationId, userId, cancellationToken);
            if (application is null) throw new AppException(ErrorCode.ApplicationNotFound);
            if (application.Status != ApplicationStatus.Pending)
                throw new AppException(ErrorCode.ApplicationInvalidStateTransition);

            var now = clock.UtcNow;
            ApplicationTransitions.Apply(application, ApplicationStatus.Withdrawn, now);
            application.StatusReason = "MANUAL_WITHDRAWAL";
            await applicationRepository.UpdateAsync(application, cancellationToken);
            await applicationRepository.AddStatusHistoryAsync(new ApplicationStatusHistory
            {
                ApplicationId = application.Id, ActorUserId = userId, OldStatus = "PENDING", NewStatus = "WITHDRAWN",
                ReasonCode = "MANUAL_WITHDRAWAL", CreatedAtUtc = now
            }, cancellationToken);

            var recruiterId = application.Job.RecruiterId;
            await applicationRepository.AddNotificationWithOutboxAsync(new Notification
            {
                UserId = recruiterId, NotificationType = "APPLICATION_WITHDRAWN",
                Title = "Ứng viên đã rút đơn",
                Content = $"Một ứng viên đã rút đơn ứng tuyển công việc '{application.Job.Title}'.",
                CreatedAtUtc = now
            }, new NotificationOutbox
            {
                EventKey = $"APP_STATUS:{application.Id}:WITHDRAWN:{recruiterId}",
                EventType = "APPLICATION_WITHDRAWN", RecipientUserId = recruiterId, ApplicationId = application.Id,
                Payload = JsonSerializer.Serialize(new
                {
                    targetUrl = ApplicationNotificationLinks.Candidate(application.JobId, application.Id),
                    applicationId = application.Id, jobId = application.JobId, jobTimeSlotId = application.JobTimeSlotId,
                    oldStatus = "PENDING", newStatus = "WITHDRAWN", reasonCode = "MANUAL_WITHDRAWAL", occurredAtUtc = now
                }),
                DeliveryStatus = NotificationOutboxDeliveryStatus.Pending, CreatedAtUtc = now
            }, cancellationToken);
            // PENDING has no reservation. Keep the application and submitted CV; do not alter shift capacity.
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return Result.Success();
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await unitOfWork.RollbackTransactionAsync(recovery.Token); }
            catch (Exception rollbackError) { logger?.LogError(rollbackError, "Application withdrawal rollback failed."); }
            throw;
        }
    }
}
