namespace CampusJob.Application.Abstractions.Security;

/// <summary>
/// Dịch vụ giám sát ngầm và kiểm đếm hành vi người dùng qua Redis/Cache (NS-17).
/// </summary>
public interface IAnomalySpamTracker
{
    /// <summary>
    /// Ghi nhận 1 hành động của người dùng trong khoảng thời gian sliding window.
    /// </summary>
    Task RecordActivityAsync(string userId, string action, TimeSpan? window = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lấy số lần thực hiện hành động của người dùng trong window hiện tại.
    /// </summary>
    Task<int> GetActivityCountAsync(string userId, string action, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lấy danh sách các UserId đang có hoạt động cần kiểm toán (audit).
    /// </summary>
    Task<IReadOnlyList<string>> GetMonitoredUsersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Xóa toàn bộ dữ liệu kiểm toán hành vi của một user sau khi đã xử lý (khóa hoặc bỏ qua).
    /// </summary>
    Task ClearUserActivityAsync(string userId, CancellationToken cancellationToken = default);
}
