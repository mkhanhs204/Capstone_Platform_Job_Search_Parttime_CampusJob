using CampusJob.API.Hubs;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Application.Features.Notifications.DTOs;
using Microsoft.AspNetCore.SignalR;

namespace CampusJob.API.Realtime;

public class SignalRNotificationPublisher : IRealtimeNotifier
{
    private readonly IHubContext<NotificationHub> _hubContext;

    public SignalRNotificationPublisher(IHubContext<NotificationHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task SendNotificationToUserAsync(string userId, RealtimeNotificationEvent notification, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentNullException.ThrowIfNull(notification);
        return _hubContext.Clients.Group(NotificationHub.UserGroup(userId))
            .SendAsync("ReceiveNotification", notification, cancellationToken);
    }
}
