namespace CampusJob.Infrastructure.BackgroundJobs;

public sealed class NotificationOutboxOptions
{
    public const string SectionName = "NotificationOutbox";
    public bool Enabled { get; set; } = true;
    public int IntervalSeconds { get; set; } = 30;
    public int BatchSize { get; set; } = 50;
    public int LeaseSeconds { get; set; } = 120;
    public int DeliveryTimeoutSeconds { get; set; } = 15;
    public int CompletionTimeoutSeconds { get; set; } = 10;

    public bool IsValid() => IntervalSeconds is >= 1 and <= 300 && BatchSize is >= 1 and <= 500
        && DeliveryTimeoutSeconds is >= 1 and <= 300 && CompletionTimeoutSeconds is >= 1 and <= 60
        && LeaseSeconds is <= 3600 && LeaseSeconds >= DeliveryTimeoutSeconds + CompletionTimeoutSeconds + 5;
}
