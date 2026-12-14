namespace CampusJob.Application.Abstractions.ExternalServices;

public sealed record PushBatchResult(
    int SuccessCount,
    int FailureCount,
    IReadOnlyList<string> InvalidTokens,
    bool SkippedNotConfigured = false)
{
    // Only needed to avoid replaying successful devices after a partial multicast.
    public IReadOnlyList<string> AcceptedTokens { get; init; } = [];
    public static PushBatchResult Empty { get; } = new(0, 0, Array.Empty<string>(), false);
    public static PushBatchResult NotConfigured { get; } = new(0, 0, Array.Empty<string>(), true);
}

public interface IPushSender
{
    Task SendPushNotificationAsync(
        string deviceToken,
        string title,
        string body,
        IDictionary<string, string>? data = null,
        CancellationToken cancellationToken = default);

    Task<PushBatchResult> SendMulticastAsync(
        IReadOnlyList<string> deviceTokens,
        string title,
        string body,
        IDictionary<string, string>? data = null,
        CancellationToken cancellationToken = default);
}
