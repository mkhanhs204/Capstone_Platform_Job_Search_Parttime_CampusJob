namespace CampusJob.Infrastructure.BackgroundJobs;

public sealed class ExpiredTokenSweeperOptions
{
    public const string SectionName = "ExpiredTokenSweeper";

    public bool Enabled { get; set; } = true;
    public int OutboxRetentionDays { get; set; } = 14;
    public int LogRetentionDays { get; set; } = 90;
    public int BatchSize { get; set; } = 200;
    public int ScanIntervalMinutes { get; set; } = 30;
}
