namespace CampusJob.Infrastructure.Integrations.Resend;

public class ResendSettings
{
    public const string SectionName = "Resend";

    public string ApiKey { get; set; } = string.Empty;

    public string FromEmail { get; set; } = "noreply@unihire.online";

    public string FromName { get; set; } = "CampusJob";
}
