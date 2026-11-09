using System.Diagnostics;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Logging;
using CampusJob.Domain.Enums;

namespace CampusJob.Infrastructure.Logging;

public static class AuditJob
{
    public static async Task<int?> RunAsync(ISystemAudit? audit, string name, Func<Task<int?>> work,
        CancellationToken cancellationToken, bool recordEmptyRuns = true)
    {
        using var scope = AuditLog.Begin(new(Source: name));
        var watch = Stopwatch.StartNew();
        var start = AuditLog.Create("JOB_STARTED", "Bắt đầu xử lý tác vụ nền.", new { job = name });
        if (recordEmptyRuns && audit is not null) await audit.WriteAsync(start, CancellationToken.None);
        try
        {
            var count = await work();
            if (audit is not null && (recordEmptyRuns || count > 0))
            {
                if (!recordEmptyRuns) await audit.WriteAsync(start, CancellationToken.None);
                var complete = AuditLog.Create("JOB_COMPLETED", "Hoàn thành tác vụ nền.", new { job = name, durationMs = watch.ElapsedMilliseconds, processedRecords = count, failedRecords = 0 });
                complete.DurationMilliseconds = watch.ElapsedMilliseconds;
                await audit.WriteAsync(complete, CancellationToken.None);
            }
            return count;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (audit is not null && recordEmptyRuns) await audit.WriteAsync(AuditLog.Create("JOB_CANCELLED", "Tác vụ nền dừng theo yêu cầu của hệ thống.", new { job = name, durationMs = watch.ElapsedMilliseconds }, level: SystemLogLevel.Warning));
            throw;
        }
        catch (Exception exception)
        {
            if (audit is not null)
            {
                if (!recordEmptyRuns) await audit.WriteAsync(start, CancellationToken.None);
                var failed = AuditLog.Create("JOB_FAILED", "Tác vụ nền gặp lỗi.", new { job = name, durationMs = watch.ElapsedMilliseconds, processedRecords = (int?)null, failedRecords = (int?)null }, level: SystemLogLevel.Error, exception: exception);
                failed.DurationMilliseconds = watch.ElapsedMilliseconds;
                await audit.WriteAsync(failed, CancellationToken.None);
            }
            throw;
        }
    }
}
