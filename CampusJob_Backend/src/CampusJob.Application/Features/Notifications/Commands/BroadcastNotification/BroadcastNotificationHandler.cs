using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Notifications.DTOs;
using CampusJob.Domain.Entities;
using System.Text.Json;

namespace CampusJob.Application.Features.Notifications.Commands.BroadcastNotification;

public sealed class BroadcastNotificationHandler(
    INotificationBroadcastRepository repository,
    INotificationOutboxRepository outboxRepository,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock)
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
        var broadcastId = Guid.NewGuid().ToString("N");
        foreach (var notification in notifications)
        {
            await outboxRepository.AddAsync(notification, new NotificationOutbox
            {
                EventKey = $"BROADCAST:{broadcastId}:{notification.UserId}", EventType = "SYSTEM_ANNOUNCEMENT",
                RecipientUserId = notification.UserId, CreatedAtUtc = now,
                Payload = JsonSerializer.Serialize(new { broadcastId, notificationType = type, targetRole, totalSent = notifications.Length, createdAtUtc = now })
            }, cancellationToken);
        }
        // A single SaveChanges transaction persists the whole audience and its outbox.
        // TotalSent is retained for the existing API contract; it counts queued inbox items.
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<BroadcastNotificationResultDto>.Success(new(true, notifications.Length, title, type, targetRole, now));
    }
}
