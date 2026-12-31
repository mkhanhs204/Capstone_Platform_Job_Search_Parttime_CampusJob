using System.Diagnostics;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.Integrations.TomTom;

/// <summary>
/// Gói miễn phí giới hạn số lời gọi mỗi giây. Một lượt kiểm tra cả tuần bắn nhiều lời gọi cùng lúc nên phải giãn ra,
/// nếu không TomTom trả 429 và kết quả rơi về ước tính không tính kẹt xe.
/// </summary>
public sealed class TomTomPacer(IOptions<TomTomSettings> settings)
{
    private readonly object _gate = new();
    private readonly long _interval = settings.Value.RequestsPerSecond > 0
        ? Stopwatch.Frequency / settings.Value.RequestsPerSecond
        : 0;
    private long _next;

    public Task WaitAsync(CancellationToken cancellationToken = default)
    {
        long now, slot;
        lock (_gate)
        {
            now = Stopwatch.GetTimestamp();
            slot = Math.Max(now, _next);
            _next = slot + _interval;
        }

        return slot > now
            ? Task.Delay(Stopwatch.GetElapsedTime(now, slot), cancellationToken)
            : Task.CompletedTask;
    }
}
