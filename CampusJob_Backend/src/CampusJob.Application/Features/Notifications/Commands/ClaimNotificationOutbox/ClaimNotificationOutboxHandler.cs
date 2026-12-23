using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Notifications.DTOs;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.Notifications.Commands.ClaimNotificationOutbox;

public sealed record ClaimNotificationOutboxCommand(long OutboxId, int LeaseSeconds = 120, int MaxAttempts = 4);

public sealed class ClaimNotificationOutboxHandler(INotificationOutboxRepository repository, IUnitOfWork unitOfWork,
    IClock clock, ILogger<ClaimNotificationOutboxHandler> logger)
{
    public async Task<Result<NotificationOutboxClaimDto?>> HandleAsync(ClaimNotificationOutboxCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(command.OutboxId);
        if (command.LeaseSeconds is < 1 or > 3600) throw new ArgumentOutOfRangeException(nameof(command.LeaseSeconds));
        if (command.MaxAttempts is < 1 or > 11) throw new ArgumentOutOfRangeException(nameof(command.MaxAttempts));
        await unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
        try
        {
            var row = await repository.GetForUpdateAsync(command.OutboxId, true, cancellationToken);
            var now = clock.UtcNow; // Eligibility must be evaluated after acquiring the lock.
            if (row is null || !NotificationDispatchPolicy.IsEligible(row, now))
            {
                await unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<NotificationOutboxClaimDto?>.Success(null);
            }
            string? failure = null;
            var retryable = false;
            if (row.DeliveredAtUtc is not null)
                failure = "OUTBOX_DELIVERY_STATE_INVALID";
            else if (row.DeliveryStatus == NotificationOutboxDeliveryStatus.Processing)
            {
                failure = "DISPATCH_LEASE_EXPIRED";
                retryable = !string.IsNullOrWhiteSpace(row.ClaimToken) && row.ClaimedUntilUtc is not null;
            }
            else if (row.AttemptCount >= command.MaxAttempts)
                failure = "DISPATCH_ATTEMPTS_EXHAUSTED";
            else if (row.ClaimToken is not null || row.ClaimedUntilUtc is not null)
                failure = "OUTBOX_DELIVERY_STATE_INVALID";

            RealtimeNotificationEvent? notification = null;
            IReadOnlyList<long>? acceptedDevices = null;
            CampusJob.Domain.Entities.User? recipient = null;
            if (failure is null)
            {
                try { notification = NotificationOutboxEvent.ToRealtimeEvent(row, out acceptedDevices); }
                catch (AppException) { failure = "OUTBOX_EVENT_INVALID"; }
                if (failure is null)
                {
                    var receipt = await repository.GetNotificationForDispatchAsync(row.NotificationId!.Value, cancellationToken);
                    recipient = receipt?.User;
                    if (receipt is null || receipt.UserId != row.RecipientUserId || receipt.SourceEventKey != row.EventKey
                        || receipt.SourceEventType != row.EventType || receipt.SourceApplicationId != row.ApplicationId)
                        failure = "OUTBOX_RECEIPT_INVALID";
                    else if (receipt.User is null || receipt.User.AccountStatus is not (AccountStatus.Active or AccountStatus.PendingVerification))
                        failure = "RECIPIENT_NOT_ELIGIBLE";
                }
            }
            if (failure is not null)
            {
                NotificationDispatchPolicy.Fail(row, now, failure, retryable, command.MaxAttempts);
                await unitOfWork.CommitTransactionAsync(cancellationToken);
                logger.LogWarning("Outbox {OutboxId} requires retry or review: {FailureCode}.", row.Id, failure);
                return Result<NotificationOutboxClaimDto?>.Success(null);
            }
            row.DeliveryStatus = NotificationOutboxDeliveryStatus.Processing;
            row.ClaimToken = Guid.NewGuid().ToString("N");
            row.ClaimedUntilUtc = now.AddSeconds(command.LeaseSeconds);
            row.AttemptCount++;
            row.NextAttemptAtUtc = null;
            row.LastError = null;
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return Result<NotificationOutboxClaimDto?>.Success(new(row.Id, row.ClaimToken, row.RecipientUserId,
                row.AttemptCount, row.ClaimedUntilUtc.Value, notification!, row.RealtimeDeliveredAtUtc.HasValue,
                row.EmailDeliveredAtUtc.HasValue, recipient?.AccountStatus == AccountStatus.Active ? recipient.Email : null,
                recipient?.FullName ?? recipient?.Username, row.EventType, row.PushDeliveredAtUtc.HasValue, acceptedDevices));
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await unitOfWork.RollbackTransactionAsync(recovery.Token); }
            catch { logger.LogError("Outbox claim rollback failed for {OutboxId}.", command.OutboxId); }
            throw;
        }
    }
}
