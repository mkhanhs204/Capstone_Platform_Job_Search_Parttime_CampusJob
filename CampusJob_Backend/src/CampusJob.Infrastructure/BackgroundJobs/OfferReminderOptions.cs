namespace CampusJob.Infrastructure.BackgroundJobs;

public sealed class OfferReminderOptions
{
    public const string SectionName = "OfferReminder";
    public int BatchSize { get; set; } = 100;
}
