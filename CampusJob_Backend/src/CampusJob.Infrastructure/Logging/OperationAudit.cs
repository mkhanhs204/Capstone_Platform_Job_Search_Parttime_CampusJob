using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Logging;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Restore;

namespace CampusJob.Infrastructure.Logging;

public static class OperationAudit
{
    public static Task RecordAsync(ISystemAudit? audit, string operation, string phase, long id, string? requester,
        long durationMs = 0, int attempt = 1, long? backupId = null, Exception? exception = null)
    {
        if (audit is null) return Task.CompletedTask;
        var activity = operation == "BACKUP" ? "sao lưu" : "khôi phục";
        var message = phase switch
        {
            "STARTED" => $"Bắt đầu {activity} dữ liệu.",
            "COMPLETED" => $"Hoàn tất {activity} dữ liệu.",
            "FAILED" => $"Tác vụ {activity} dữ liệu thất bại.",
            "INTERRUPTED" => $"Tác vụ {activity} dữ liệu bị gián đoạn.",
            _ => $"Tác vụ {activity} hết quyền sở hữu hoặc đã quá hạn xử lý."
        };
        var mysql = exception as MySqlRestoreException;
        if (mysql is not null) message = mysql.Message;
        var log = AuditLog.Create(operation + "_" + phase, message,
            new { backupId = operation == "BACKUP" ? id : backupId, restoreId = operation == "RESTORE" ? (long?)id : null,
                requestedBy = requester, executor = "BackgroundWorker", durationMs, attempt, result = phase,
                errorCode = mysql?.Diagnostic.Number is int number ? $"MYSQL_{number}" :
                    exception is TimeoutException ? "TIMEOUT" : exception?.GetType().Name,
                restoreStage = mysql?.Stage.ToString(), mysqlExitCode = mysql?.ExitCode,
                sqlState = mysql?.Diagnostic.SqlState, sqlLine = mysql?.Diagnostic.Line, table = mysql?.Table },
            level: phase is "FAILED" or "INTERRUPTED" ? SystemLogLevel.Error : phase == "LEASE_LOST" ? SystemLogLevel.Warning : SystemLogLevel.Information,
            exception: exception, metadata: new(ActorId: requester, Source: operation == "BACKUP" ? "DatabaseBackupWorker" : "DatabaseRestoreWorker"));
        log.DurationMilliseconds = durationMs;
        return audit.WriteAsync(log, CancellationToken.None);
    }
}
