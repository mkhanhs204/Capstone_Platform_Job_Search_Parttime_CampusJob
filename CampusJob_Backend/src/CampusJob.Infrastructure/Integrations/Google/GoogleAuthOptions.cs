namespace CampusJob.Infrastructure.Integrations.Google;

public sealed class GoogleAuthOptions
{
    public const string SectionName = "GoogleAuth";

    public string ClientId { get; set; } = string.Empty;

    public int TimeoutSeconds { get; set; } = 10;
}