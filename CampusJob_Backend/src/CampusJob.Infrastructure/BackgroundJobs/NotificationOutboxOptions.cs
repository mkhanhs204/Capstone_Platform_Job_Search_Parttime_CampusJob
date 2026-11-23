namespace CampusJob.Infrastructure.BackgroundJobs;

public sealed class NotificationOutboxOptions
{
    public const string SectionName = "NotificationOutbox";
    public bool Enabled { get; set; } = true;
    public int IntervalSeconds { get; set; } = 30;
    public int PollIntervalSeconds { get => IntervalSeconds; set => IntervalSeconds = value; }
    public int BatchSize { get; set; } = 50;
    public int LeaseSeconds { get; set; } = 120;
    public int DeliveryTimeoutSeconds { get; set; } = 15;
    public int CompletionTimeoutSeconds { get; set; } = 10;
    // Compatibility names from develop. The lease is authoritative for recovery.
    public int MaxAttempts { get; set; } = 3; // retries after the initial attempt
    public int StuckProcessingTimeoutMinutes { get => (int)Math.Ceiling(LeaseSeconds / 60d); set => LeaseSeconds = checked(value * 60); }
    public bool EnableRealtimeDelivery { get; set; } = true;
    public bool EnableEmailDelivery { get; set; } = true;
    public bool EnablePushDelivery { get; set; } = false;

    public bool IsValid()
    {
        var enabledChannels = (EnableRealtimeDelivery ? 1 : 0) + (EnableEmailDelivery ? 1 : 0) + (EnablePushDelivery ? 1 : 0);
        var channelFactor = Math.Max(1, enabledChannels);
        return IntervalSeconds is >= 1 and <= 300 && BatchSize is >= 1 and <= 500
            && DeliveryTimeoutSeconds is >= 1 and <= 300 && CompletionTimeoutSeconds is >= 1 and <= 60
            && MaxAttempts is >= 0 and <= 10
            && LeaseSeconds is <= 3600 && LeaseSeconds >= (DeliveryTimeoutSeconds + CompletionTimeoutSeconds) * channelFactor + CompletionTimeoutSeconds + 5;
    }
}
