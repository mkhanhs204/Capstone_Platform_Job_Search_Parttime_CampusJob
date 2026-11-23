namespace CampusJob.Infrastructure.BackgroundJobs;

public sealed class HighMatchAlertOptions
{
    public const string SectionName = "HighMatchAlert";
    public bool Enabled { get; set; } = true;
    public int ScanIntervalSeconds { get; set; } = 60;
    public int LookbackHours { get; set; } = 72;
    public int MaxJobsPerDigest { get; set; } = 10;
    public int BatchSizeSeekers { get; set; } = 100;
    public int MatchingCandidateLimit { get; set; } = 30;
}
