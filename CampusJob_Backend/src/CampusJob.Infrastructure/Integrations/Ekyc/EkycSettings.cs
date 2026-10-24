namespace CampusJob.Infrastructure.Integrations.Ekyc;

public class EkycSettings
{
    public string BaseUrl { get; set; } = "http://localhost:8001";
    public string InternalSecretKey { get; set; } = "your-ekyc-internal-secret-key";
    public int TimeoutSeconds { get; set; } = 60;
}
