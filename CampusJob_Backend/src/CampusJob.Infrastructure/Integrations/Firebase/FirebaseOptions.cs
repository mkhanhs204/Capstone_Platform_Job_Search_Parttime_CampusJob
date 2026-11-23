namespace CampusJob.Infrastructure.Integrations.Firebase;

public sealed class FirebaseOptions
{
    public const string SectionName = "Firebase";
    public bool Enabled { get; set; } = true;
    public string CredentialsPath { get; set; } = ".local/firebase-service-account.json";
    public string AndroidChannelId { get; set; } = "high_match_job_alerts";
}
