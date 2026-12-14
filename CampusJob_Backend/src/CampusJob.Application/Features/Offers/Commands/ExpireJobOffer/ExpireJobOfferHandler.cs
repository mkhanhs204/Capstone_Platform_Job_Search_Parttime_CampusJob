using System.Text.Json;
using CampusJob.Application.Features.Notifications;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Applications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.Offers.Commands.ExpireJobOffer;

public sealed record ExpireJobOfferCommand(long ApplicationId, string JobSeekerId);

// Internal maintenance command. Each invocation must have its own DI scope and transaction.
public class ExpireJobOfferHandler(IApplicationRepository applications, IUnitOfWork unitOfWork, IClock clock,
    ILogger<ExpireJobOfferHandler> logger)
{
    public async Task<Result<bool>> HandleAsync(ExpireJobOfferCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(command.ApplicationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.JobSeekerId);
        cancellationToken.ThrowIfCancellationRequested();
        await unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
        try
        {
            var snapshot = await applications.GetSeekerOfferMutationSnapshotAsync(command.JobSeekerId, command.ApplicationId, cancellationToken);
            var item = snapshot.Applications.SingleOrDefault(row => row.Id == command.ApplicationId && row.JobSeekerId == command.JobSeekerId);
            var now = clock.UtcNow; // Read after lock waits, using the same policy as confirm/decline.
            if (item is null || item.Status != ApplicationStatus.Offered)
            {
                await unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<bool>.Success(false);
            }
            var window = OfferDeadlinePolicy.Evaluate(item, now);
            if (!window.HasValidOfferTerms || item.OfferedAtUtc > now)
            {
                logger.LogWarning("Offer expiration skipped invalid terms for application {ApplicationId}; data repair is required.", item.Id);
                await unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<bool>.Success(false);
            }
            if (!window.IsExpired)
            {
                await unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<bool>.Success(false);
            }
            ApplicationTransitions.Apply(item, ApplicationStatus.OfferExpired, now);
            item.StatusReason = "OFFER_EXPIRED";
            // Expiry is a system action, not a seeker response. Preserve response/CV/AI fields.
            await applications.UpdateAsync(item, cancellationToken);
            await applications.AddStatusHistoryAsync(new ApplicationStatusHistory
            {
                ApplicationId = item.Id, ActorUserId = null, OldStatus = "OFFERED", NewStatus = "OFFER_EXPIRED",
                ReasonCode = "OFFER_EXPIRED", Details = "System expired the unanswered offer at its response deadline.", CreatedAtUtc = now
            }, cancellationToken);
            foreach (var recipient in new[] { item.JobSeekerId, item.Job.RecruiterId }.Distinct(StringComparer.Ordinal))
            {
                await applications.AddNotificationWithOutboxAsync(new Notification
                {
                    UserId = recipient, NotificationType = "JOB_OFFER_EXPIRED", Title = "Lời mời nhận việc đã hết hạn",
                    Content = $"Lời mời nhận việc cho công việc '{item.Job.Title}' đã hết hạn phản hồi.", CreatedAtUtc = now
                }, new NotificationOutbox
                {
                    EventKey = $"OFFER_EXPIRATION:{item.Id}:{recipient}", EventType = "APPLICATION_OFFER_EXPIRED",
                    RecipientUserId = recipient, ApplicationId = item.Id,
                    Payload = JsonSerializer.Serialize(new { applicationId = item.Id, jobId = item.JobId,
                        targetUrl = recipient == item.JobSeekerId
                            ? ApplicationNotificationLinks.ApplicationDetail(item.Id)
                            : ApplicationNotificationLinks.Candidate(item.JobId, item.Id),
                        jobTimeSlotId = item.JobTimeSlotId, newStatus = "OFFER_EXPIRED", expiredAtUtc = now,
                        offerExpiresAtUtc = window.EffectiveDeadlineUtc }),
                    DeliveryStatus = NotificationOutboxDeliveryStatus.Pending, CreatedAtUtc = now
                }, cancellationToken);
            }
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return Result<bool>.Success(true);
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await unitOfWork.RollbackTransactionAsync(recovery.Token); }
            catch (Exception error) { logger.LogError(error, "Offer expiration rollback failed for application {ApplicationId}.", command.ApplicationId); }
            throw;
        }
    }
}
