namespace CampusJob.Application.Abstractions.ExternalServices;

public interface IPushSender
{
    Task SendPushNotificationAsync(string deviceToken, string title, string body, IDictionary<string, string>? data = null, CancellationToken cancellationToken = default);
}
