using System.Text.Json;

using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Applications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.Jobs.Commands.AutoCompleteOverdueApplications;

// One command/transaction per DI scope. A scheduler must discard that scope after any failure.
// Keep Hoang's feature/handler name and completion event contract for integration.
public class AutoCompleteOverdueApplicationsHandler(
    IApplicationRepository applicationRepository,
    IJobSeekerCvRepository cvRepository,
    IUnitOfWork unitOfWork,
    IClock clock,
    ILogger<AutoCompleteOverdueApplicationsHandler>? logger = null)
{
    public async Task<Result<bool>> HandleAsync(AutoCompleteOverdueApplicationCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(command.ApplicationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.JobSeekerId);
        cancellationToken.ThrowIfCancellationRequested();

        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            // Same owner -> application lock order as apply/withdraw/CV mutations.
            var owner = await cvRepository.GetForUpdateAsync(command.JobSeekerId, cancellationToken);
            var application = owner is null ? null : await applicationRepository.GetMyApplicationForUpdateAsync(
                command.ApplicationId, command.JobSeekerId, cancellationToken);
            // Read the clock after lock acquisition, not before a possible wait.
            var nowUtc = clock.UtcNow;
            if (application is null || !ApplicationAutoCompletionPolicy.IsEligible(application, nowUtc))
            {
                await unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<bool>.Success(false);
            }

            ApplicationTransitions.Apply(application, ApplicationStatus.Completed, nowUtc,
                ApplicationTransitionFlow.AutomaticCompletion);
            application.CompletedAtUtc = nowUtc;
            application.StatusReason = "AUTO_COMPLETED_AFTER_72H";
            await applicationRepository.UpdateAsync(application, cancellationToken);
            await applicationRepository.AddStatusHistoryAsync(new ApplicationStatusHistory
            {
                ApplicationId = application.Id, ActorUserId = null,
                OldStatus = "CONFIRMED", NewStatus = "COMPLETED", ReasonCode = "AUTO_COMPLETED_AFTER_72H",
                Details = "System completed the shift after 72 hours without a final recruiter outcome.",
                CreatedAtUtc = nowUtc
            }, cancellationToken);

            var jobTitle = string.IsNullOrWhiteSpace(application.Job?.Title)
                ? $"Job #{application.JobId}" : application.Job.Title;
            await applicationRepository.AddNotificationWithOutboxAsync(new Notification
            {
                UserId = application.JobSeekerId, NotificationType = "SHIFT_COMPLETED",
                Title = "Work shift automatically completed",
                Content = $"Your shift for '{jobTitle}' on {application.JobTimeSlot.WorkDate:yyyy-MM-dd} was automatically completed after 72 hours.",
                CreatedAtUtc = nowUtc
            }, new NotificationOutbox
            {
                EventKey = $"APP_STATUS:{application.Id}:COMPLETED", EventType = "APPLICATION_COMPLETED",
                RecipientUserId = application.JobSeekerId, ApplicationId = application.Id,
                Payload = JsonSerializer.Serialize(new
                {
                    applicationId = application.Id, jobId = application.JobId,
                    jobTimeSlotId = application.JobTimeSlotId, newStatus = "COMPLETED",
                    completedAtUtc = nowUtc, autoCompleted = true
                }),
                DeliveryStatus = NotificationOutboxDeliveryStatus.Pending, CreatedAtUtc = nowUtc
            }, cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return Result<bool>.Success(true);
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await unitOfWork.RollbackTransactionAsync(recovery.Token); }
            catch (Exception rollbackError) { logger?.LogError(rollbackError, "Automatic application completion rollback failed."); }
            throw;
        }
    }
}
