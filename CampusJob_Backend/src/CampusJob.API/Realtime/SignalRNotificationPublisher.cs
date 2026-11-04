using CampusJob.API.Hubs;
using CampusJob.Application.Abstractions.Realtime;
using Microsoft.AspNetCore.SignalR;

namespace CampusJob.API.Realtime;

public class SignalRNotificationPublisher : IRealtimeNotifier
{
    private readonly IHubContext<NotificationHub> _hubContext;

    public SignalRNotificationPublisher(IHubContext<NotificationHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public async Task SendNotificationToUserAsync(string userId, string title, string message, object? payload = null, CancellationToken cancellationToken = default)
    {
        await _hubContext.Clients.Group($"user-{userId}").SendAsync("ReceiveNotification", new
        {
            Title = title,
            Message = message,
            Payload = payload,
            Timestamp = DateTime.UtcNow
        }, cancellationToken);
    }

    public async Task BroadcastMessageAsync(string groupName, string eventName, object message, CancellationToken cancellationToken = default)
    {
        await _hubContext.Clients.Group(groupName).SendAsync(eventName, message, cancellationToken);
    }

    public async Task BroadcastNotificationAsync(string title, string message, object? payload = null, CancellationToken cancellationToken = default)
    {
        await _hubContext.Clients.All.SendAsync("ReceiveNotification", new
        {
            Title = title,
            Message = message,
            Payload = payload,
            Timestamp = DateTime.UtcNow
        }, cancellationToken);
    }
}
