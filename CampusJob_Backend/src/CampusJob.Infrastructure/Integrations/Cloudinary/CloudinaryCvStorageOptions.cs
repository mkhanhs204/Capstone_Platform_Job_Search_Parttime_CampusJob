namespace CampusJob.Infrastructure.Integrations.Cloudinary;

public sealed class CloudinaryCvStorageOptions
{
    public const string SectionName = "Cloudinary";
    public string CloudName { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string ApiSecret { get; set; } = string.Empty;
    public int CvAccessLifetimeSeconds { get; set; } = 300;
}
