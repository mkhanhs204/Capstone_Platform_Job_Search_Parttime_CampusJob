using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Notifications.DTOs;
using CampusJob.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.Notifications.Commands.BroadcastNotification;

public sealed class BroadcastNotificationHandler(
    INotificationBroadcastRepository repository,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IRealtimeNotifier notifier,
    ILogger<BroadcastNotificationHandler> logger)
{
    public async Task<Result<BroadcastNotificationResultDto>> HandleAsync(
        BroadcastNotificationCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUser.UserId))
            throw new AppException(ErrorCode.AuthenticationRequired);
        if (currentUser.Role != "ADMIN")
            throw new AppException(ErrorCode.AdminAccessRequired);
        NotificationBroadcastRules.Validate(command);
        var targetRole = NotificationBroadcastRules.NormalizeTargetRole(command.TargetRole);
        var type = string.IsNullOrWhiteSpace(command.NotificationType) ? "SYSTEM" : command.NotificationType.Trim().ToUpperInvariant();
        var recipients = await repository.GetRecipientIdsAsync(targetRole, currentUser.UserId, cancellationToken);
        if (recipients.Count == 0)
            throw new AppException(ErrorCode.NotificationRecipientsNotFound);

        var now = clock.UtcNow;
        var title = command.Title!.Trim();
        var notifications = recipients.Select(userId => new Notification
        {
            UserId = userId, NotificationType = type, Title = title,
            Content = command.Content!.Trim(), CreatedAtUtc = now
        }).ToArray();
        await repository.AddNotificationsAsync(notifications, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // Realtime is best effort until the durable dispatcher is integrated.
        // Sending failure must not turn a committed broadcast into a failed create request.
        foreach (var notification in notifications)
        {
            try
            {
                await notifier.SendNotificationToUserAsync(notification.UserId, new RealtimeNotificationEvent(
                    $"notification:{notification.Id}", notification.Id, type, title, notification.Content, now,
                    new { notificationType = type, targetRole, totalSent = notifications.Length, createdAtUtc = now }), cancellationToken);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning("Realtime delivery failed for persisted notification {NotificationId}.", notification.Id);
            }
        }
        return Result<BroadcastNotificationResultDto>.Success(new(true, notifications.Length, title, type, targetRole, now));
    }
}
