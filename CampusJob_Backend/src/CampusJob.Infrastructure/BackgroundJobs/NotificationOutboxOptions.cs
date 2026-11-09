namespace CampusJob.Infrastructure.BackgroundJobs;

public sealed class NotificationOutboxOptions
{
    public const string SectionName = "NotificationOutbox";

    /// <summary>Bật/tắt xử lý hộp thư đi thông báo (JOB-03).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Chu kỳ quét hộp thư đi (giây). Mặc định: 30 giây.</summary>
    public int PollIntervalSeconds { get; set; } = 30;

    /// <summary>Số lượng bản ghi xử lý tối đa trong một lượt quét (1..500). Mặc định: 50.</summary>
    public int BatchSize { get; set; } = 50;

    /// <summary>Số lần thử lại tối đa khi gửi thất bại. Mặc định: 3 lần (1p, 5p, 15p).</summary>
    public int MaxAttempts { get; set; } = 3;

    /// <summary>Thời gian tối đa (phút) một bản ghi ở trạng thái PROCESSING trước khi được thu hồi để thử lại.</summary>
    public int StuckProcessingTimeoutMinutes { get; set; } = 5;

    /// <summary>Cho phép đẩy thông báo tức thời qua SignalR WebSocket (NS-05).</summary>
    public bool EnableRealtimeDelivery { get; set; } = true;

    /// <summary>Cho phép gửi thông báo qua Email (NS-03).</summary>
    public bool EnableEmailDelivery { get; set; } = true;
}
