namespace CampusJob.Application.Abstractions.Realtime;

public interface IRealtimeNotifier
{
    Task SendNotificationToUserAsync(Guid userId, string title, string message, object? payload = null, CancellationToken cancellationToken = default);
    Task BroadcastMessageAsync(string groupName, string eventName, object message, CancellationToken cancellationToken = default);
}
