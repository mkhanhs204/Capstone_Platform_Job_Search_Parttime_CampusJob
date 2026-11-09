namespace CampusJob.Infrastructure.BackgroundJobs;

public sealed class UnverifiedAccountPrunerOptions
{
    public const string SectionName = "UnverifiedAccountPruner";

    public bool Enabled { get; set; } = true;
    public int RetentionHours { get; set; } = 24;
    public int BatchSize { get; set; } = 100;
    public int ScanIntervalMinutes { get; set; } = 60;
}
