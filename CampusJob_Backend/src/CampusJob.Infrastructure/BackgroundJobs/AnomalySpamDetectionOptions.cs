namespace CampusJob.Infrastructure.BackgroundJobs;

public sealed class AnomalySpamDetectionOptions
{
    public const string SectionName = "AnomalySpamDetection";

    public bool Enabled { get; set; } = true;
    public int WindowSeconds { get; set; } = 60;
    public int ApplicationSpamThreshold { get; set; } = 10;
    public int PostSpamThreshold { get; set; } = 10;
    public int CommentSpamThreshold { get; set; } = 15;
    public int GeneralRequestSpamThreshold { get; set; } = 60;
    public int ScanIntervalSeconds { get; set; } = 30;
}
