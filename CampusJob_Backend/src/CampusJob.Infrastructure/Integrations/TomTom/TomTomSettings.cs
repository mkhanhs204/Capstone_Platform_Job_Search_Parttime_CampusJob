namespace CampusJob.Infrastructure.Integrations.TomTom;

public sealed class TomTomSettings
{
    public const string SectionName = "TomTom";

    public string BaseUrl { get; set; } = "https://api.tomtom.com";
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Thời gian chờ cho mỗi lần gọi.</summary>
    public int TimeoutSeconds { get; set; } = 6;

    /// <summary>Tổng thời gian, gồm cả lần thử lại.</summary>
    public int TotalBudgetSeconds { get; set; } = 10;

    public int DailyRequestLimit { get; set; } = 600;

    /// <summary>Số lời gọi tối đa mỗi giây của cả hệ thống; 0 là không giãn nhịp.</summary>
    public int RequestsPerSecond { get; set; } = 4;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && ApiKey != "your-tomtom-api-key";
}
