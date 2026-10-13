using CampusJob.Application.Abstractions.ExternalServices;

namespace CampusJob.Infrastructure.Integrations.Firebase;

public class FirebasePushSender : IPushSender
{
    public Task SendPushNotificationAsync(string deviceToken, string title, string body, IDictionary<string, string>? data = null, CancellationToken cancellationToken = default)
    {
        // Placeholder for Firebase Cloud Messaging (FCM)
        return Task.CompletedTask;
    }
}
