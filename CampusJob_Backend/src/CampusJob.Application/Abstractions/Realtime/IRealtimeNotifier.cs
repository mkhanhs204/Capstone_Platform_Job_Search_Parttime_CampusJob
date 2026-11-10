using CampusJob.Application.Features.Notifications.DTOs;

namespace CampusJob.Application.Abstractions.Realtime;

public interface IRealtimeNotifier
{
    Task SendNotificationToUserAsync(string userId, RealtimeNotificationEvent notification, CancellationToken cancellationToken = default);
}
