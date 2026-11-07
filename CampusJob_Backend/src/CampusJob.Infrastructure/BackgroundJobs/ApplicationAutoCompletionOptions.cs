namespace CampusJob.Infrastructure.BackgroundJobs;

public sealed class ApplicationAutoCompletionOptions
{
    public const string SectionName = "ApplicationAutoCompletion";

    // Enabling the 72-hour policy is an explicit environment decision.
    public bool Enabled { get; set; }
    public int BatchSize { get; set; } = 50;
}
