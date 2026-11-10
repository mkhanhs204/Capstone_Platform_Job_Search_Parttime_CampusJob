using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface INotificationOutboxRepository
{
    // Stage both records in the caller's UnitOfWork. False means the event already exists.
    Task<bool> AddAsync(Notification notification, NotificationOutbox outbox, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<long>> GetDispatchCandidateIdsAsync(DateTime nowUtc, int batchSize, long afterId = 0, CancellationToken cancellationToken = default);
    // Requires the caller's READ COMMITTED transaction. The returned row is tracked.
    Task<NotificationOutbox?> GetForUpdateAsync(long id, bool skipLocked, CancellationToken cancellationToken = default);
    Task<Notification?> GetNotificationForDispatchAsync(long id, CancellationToken cancellationToken = default);
}
