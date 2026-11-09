namespace CampusJob.Application.Abstractions.Realtime;

public interface IRealtimeNotifier
{
    Task SendNotificationToUserAsync(string userId, string title, string message, object? payload = null, CancellationToken cancellationToken = default);
    Task BroadcastMessageAsync(string groupName, string eventName, object message, CancellationToken cancellationToken = default);
    Task BroadcastNotificationAsync(string title, string message, object? payload = null, CancellationToken cancellationToken = default);
}
