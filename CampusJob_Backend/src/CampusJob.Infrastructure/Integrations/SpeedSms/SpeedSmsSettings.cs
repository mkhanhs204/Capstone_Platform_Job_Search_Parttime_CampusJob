namespace CampusJob.Infrastructure.Integrations.SpeedSms;

public class SpeedSmsSettings
{
    public const string SectionName = "SpeedSms";

    public string BaseUrl { get; set; } = "https://api.speedsms.vn/index.php";

    public string AccessToken { get; set; } = string.Empty;

    public int SmsType { get; set; } = 4;

    public string Sender { get; set; } = "Verify";

    public string OtpTemplate { get; set; } = "Ma OTP Verify cua ban la {P}";

    public int TimeoutSeconds { get; set; } = 15;
}
