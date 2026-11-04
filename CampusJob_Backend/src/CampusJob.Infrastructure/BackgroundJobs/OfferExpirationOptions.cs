namespace CampusJob.Infrastructure.BackgroundJobs;

public sealed class OfferExpirationOptions
{
    public const string SectionName = "OfferExpiration";
    public int BatchSize { get; set; } = 50;
}
