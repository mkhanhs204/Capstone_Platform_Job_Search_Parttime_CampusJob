namespace CampusJob.Infrastructure.Integrations.TrackAsia;

public class TrackAsiaSettings
{
    public const string SectionName = "TrackAsia";

    public string BaseUrl { get; set; } = "https://maps.track-asia.com";
    public string ApiKey { get; set; } = string.Empty;
    public bool NewAdmin { get; set; } = true;
    public bool IncludeOldAdmin { get; set; } = true;
    public int TimeoutSeconds { get; set; } = 15;
    public int RouteTimeoutSeconds { get; set; } = 10;
    public int RouteCacheMinutes { get; set; } = 15;
}
