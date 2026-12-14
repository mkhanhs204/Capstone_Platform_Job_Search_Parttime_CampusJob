using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Notifications.DTOs;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.Notifications.Commands.CompleteNotificationOutbox;

public sealed record CompleteNotificationOutboxCommand(long OutboxId, string ClaimToken, NotificationDispatchOutcome Outcome, int MaxAttempts = 4);

public sealed class CompleteNotificationOutboxHandler(INotificationOutboxRepository repository, IUnitOfWork unitOfWork,
    IClock clock, ILogger<CompleteNotificationOutboxHandler> logger)
{
    public async Task<Result<bool>> HandleAsync(CompleteNotificationOutboxCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(command.OutboxId);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.ClaimToken);
        await unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
        try
        {
            var row = await repository.GetForUpdateAsync(command.OutboxId, false, cancellationToken);
            var now = clock.UtcNow;
            if (row is null || row.DeliveryStatus != NotificationOutboxDeliveryStatus.Processing
                || row.ClaimToken != command.ClaimToken || row.ClaimedUntilUtc is null || row.ClaimedUntilUtc <= now)
            {
                await unitOfWork.RollbackTransactionAsync(cancellationToken);
                return Result<bool>.Success(false);
            }
            if (command.Outcome == NotificationDispatchOutcome.Delivered)
            {
                row.DeliveryStatus = NotificationOutboxDeliveryStatus.Sent;
                row.DeliveredAtUtc = now;
                row.NextAttemptAtUtc = null;
                row.LastError = null;
                row.ClaimToken = null;
                row.ClaimedUntilUtc = null;
            }
            else
            {
                var safeCode = command.Outcome switch
                {
                    NotificationDispatchOutcome.PushNotConfigured => "PUSH_NOT_CONFIGURED",
                    NotificationDispatchOutcome.TimedOut => "DELIVERY_TIMEOUT",
                    NotificationDispatchOutcome.EmailTransientFailure => "EMAIL_DELIVERY_FAILED",
                    NotificationDispatchOutcome.PushTransientFailure => "PUSH_DELIVERY_FAILED",
                    _ => "REALTIME_DELIVERY_FAILED"
                };
                NotificationDispatchPolicy.Fail(row, now, safeCode,
                    command.Outcome is NotificationDispatchOutcome.TransientFailure or NotificationDispatchOutcome.TimedOut
                        or NotificationDispatchOutcome.EmailTransientFailure or NotificationDispatchOutcome.PushTransientFailure
                        or NotificationDispatchOutcome.PushNotConfigured, command.MaxAttempts);
            }
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return Result<bool>.Success(true);
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await unitOfWork.RollbackTransactionAsync(recovery.Token); }
            catch { logger.LogError("Outbox completion rollback failed for {OutboxId}.", command.OutboxId); }
            throw;
        }
    }
}
