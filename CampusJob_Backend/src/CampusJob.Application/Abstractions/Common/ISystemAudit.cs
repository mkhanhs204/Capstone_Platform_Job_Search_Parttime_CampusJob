using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Common;

public interface ISystemAudit
{
    Task WriteAsync(SystemLog log, CancellationToken cancellationToken = default);
    async Task WriteBatchAsync(IReadOnlyCollection<SystemLog> logs, CancellationToken cancellationToken = default)
    {
        foreach (var log in logs) await WriteAsync(log, cancellationToken).ConfigureAwait(false);
    }
}
