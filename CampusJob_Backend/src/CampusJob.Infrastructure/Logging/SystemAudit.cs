using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Logging;
using CampusJob.Domain.Entities;
using CampusJob.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace CampusJob.Infrastructure.Logging;

public sealed class SystemAudit(IServiceScopeFactory scopes, ILogger<SystemAudit> logger) : ISystemAudit
{
    public Task WriteAsync(SystemLog log, CancellationToken cancellationToken = default) =>
        AuditPersistence.WriteAsync(scopes, logger, log, cancellationToken);
    public Task WriteBatchAsync(IReadOnlyCollection<SystemLog> logs, CancellationToken cancellationToken = default) =>
        AuditPersistence.WriteBatchAsync(scopes, logger, logs, cancellationToken);
}

internal static class AuditPersistence
{
    internal static Task WriteAsync(IServiceScopeFactory scopes, ILogger logger, SystemLog log, CancellationToken cancellationToken) =>
        WriteBatchAsync(scopes, logger, [log], cancellationToken);

    internal static async Task WriteBatchAsync(IServiceScopeFactory scopes, ILogger logger, IReadOnlyCollection<SystemLog> logs, CancellationToken cancellationToken)
    {
        if (logs.Count == 0) return;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            db.SystemLogs.AddRange(logs.Select(AuditLog.Sanitize));
            // EF builds its model on first use; reserve the timeout for database I/O.
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            await db.SaveChangesAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Host is shutting down; ignore audit persistence cancellation.
        }
        catch (ObjectDisposedException)
        {
            // Service provider or logger is already disposed during host shutdown.
        }
        catch (Exception exception)
        {
            try
            {
                foreach (var log in logs)
                    logger.LogWarning("Cannot persist system event {EventType}; error type {ExceptionType}. Sanitized audit fallback: {AuditRecord}",
                        log.EventType, exception.GetType().Name, JsonSerializer.Serialize(AuditLog.Sanitize(log)));
            }
            catch (ObjectDisposedException)
            {
                // Ignore if EventLogLogger is already disposed.
            }
            catch (AggregateException)
            {
                // Ignore logger disposal aggregate exceptions during shutdown.
            }
        }
    }
}
