using System.Diagnostics;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Logging;
using CampusJob.Domain.Enums;

namespace CampusJob.Infrastructure.Logging;

public static class ExternalAudit
{
    public static async Task<T> RunAsync<T>(ISystemAudit? audit, string service, string operation,
        Func<Task<T>> send, CancellationToken cancellationToken, int attempt = 1)
    {
        var watch = Stopwatch.StartNew();
        try
        {
            var result = await send().ConfigureAwait(false);
            if (result is HttpResponseMessage response && !response.IsSuccessStatusCode)
                await FailureAsync(audit, service, operation, $"HTTP_{(int)response.StatusCode}", watch.ElapsedMilliseconds, attempt);
            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            await FailureAsync(audit, service, operation, exception is OperationCanceledException or TimeoutException ? "TIMEOUT" :
                exception is HttpRequestException { StatusCode: { } code } ? $"HTTP_{(int)code}" : exception.GetType().Name,
                watch.ElapsedMilliseconds, attempt, exception);
            throw;
        }
    }

    public static Task FailureAsync(ISystemAudit? audit, string service, string operation, string errorCode,
        long durationMs = 0, int attempt = 1, Exception? exception = null)
    {
        if (audit is null) return Task.CompletedTask;
        var errorDetail = exception?.Message;
        if (!string.IsNullOrWhiteSpace(errorDetail) && errorDetail.Length > 500)
            errorDetail = errorDetail[..500];
        var message = string.IsNullOrWhiteSpace(errorDetail)
            ? $"Gọi dịch vụ bên ngoài {service}.{operation} thất bại ({errorCode})."
            : $"Gọi dịch vụ bên ngoài {service}.{operation} thất bại ({errorCode}): {errorDetail}";
        var log = AuditLog.Create("EXTERNAL_SERVICE_FAILED", message,
            new { service, operation, errorCode, errorDetail, durationMs, attempt, retryCount = Math.Max(0, attempt - 1) },
            SystemLogCategory.System, SystemLogLevel.Error, exception);
        log.Source = service;
        log.DurationMilliseconds = durationMs;
        if (exception is HttpRequestException { StatusCode: { } httpStatus })
            log.StatusCode = (int)httpStatus;
        return audit.WriteAsync(log, CancellationToken.None);
    }
}
