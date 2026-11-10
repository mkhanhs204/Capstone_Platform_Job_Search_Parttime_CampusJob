using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Notifications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class NotificationOutboxRepository(CampusJobDbContext dbContext) : INotificationOutboxRepository
{
    public async Task<IReadOnlyList<long>> GetDispatchCandidateIdsAsync(DateTime nowUtc, int batchSize, long afterId = 0, CancellationToken cancellationToken = default)
    {
        if (batchSize is < 1 or > 500) throw new ArgumentOutOfRangeException(nameof(batchSize));
        ArgumentOutOfRangeException.ThrowIfNegative(afterId);
        return await dbContext.NotificationOutboxes.AsNoTracking()
            .Where(row => row.Id > afterId && row.PayloadVersion == NotificationOutboxEvent.CurrentVersion
                && ((row.DeliveryStatus == NotificationOutboxDeliveryStatus.Pending && (row.NextAttemptAtUtc == null || row.NextAttemptAtUtc <= nowUtc))
                    || (row.DeliveryStatus == NotificationOutboxDeliveryStatus.Failed && row.NextAttemptAtUtc != null && row.NextAttemptAtUtc <= nowUtc)
                    || (row.DeliveryStatus == NotificationOutboxDeliveryStatus.Processing && (row.ClaimedUntilUtc == null || row.ClaimedUntilUtc <= nowUtc))))
            .OrderBy(row => row.Id).Take(batchSize).Select(row => row.Id).ToListAsync(cancellationToken);
    }

    public async Task<NotificationOutbox?> GetForUpdateAsync(long id, bool skipLocked, CancellationToken cancellationToken = default)
    {
        if (dbContext.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Outbox mutation requires an active transaction.");
        var rows = skipLocked
            ? await dbContext.NotificationOutboxes.FromSqlInterpolated($"SELECT * FROM notification_outbox WHERE id = {id} FOR UPDATE SKIP LOCKED").AsTracking().ToListAsync(cancellationToken)
            : await dbContext.NotificationOutboxes.FromSqlInterpolated($"SELECT * FROM notification_outbox WHERE id = {id} FOR UPDATE").AsTracking().ToListAsync(cancellationToken);
        return rows.SingleOrDefault();
    }

    public Task<Notification?> GetNotificationForDispatchAsync(long id, CancellationToken cancellationToken = default) =>
        dbContext.Notifications.AsNoTracking().Include(row => row.User).SingleOrDefaultAsync(row => row.Id == id, cancellationToken);

    public async Task<bool> AddAsync(Notification notification, NotificationOutbox outbox, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        NotificationOutboxEvent.Validate(notification, outbox);
        // Include staged records: a database-only lookup misses duplicates before SaveChanges.
        var existingOutbox = dbContext.NotificationOutboxes.Local.FirstOrDefault(row => row.EventKey == outbox.EventKey)
            ?? await dbContext.NotificationOutboxes.AsNoTracking().SingleOrDefaultAsync(row => row.EventKey == outbox.EventKey, cancellationToken);
        if (existingOutbox is not null)
        {
            if (existingOutbox.RecipientUserId != outbox.RecipientUserId || existingOutbox.EventType != outbox.EventType
                || existingOutbox.ApplicationId != outbox.ApplicationId)
                throw new AppException(ErrorCode.NotificationEventConflict);
            return false;
        }
        var existingNotification = dbContext.Notifications.Local.FirstOrDefault(row => row.SourceEventKey == outbox.EventKey)
            ?? await dbContext.Notifications.AsNoTracking().SingleOrDefaultAsync(row => row.SourceEventKey == outbox.EventKey, cancellationToken);
        if (existingNotification is not null)
        {
            if (existingNotification.UserId != outbox.RecipientUserId || existingNotification.SourceEventType != outbox.EventType
                || existingNotification.SourceApplicationId != outbox.ApplicationId)
                throw new AppException(ErrorCode.NotificationEventConflict);
            // A delivered outbox may already have been removed by retention. Do not resend it.
            return false;
        }
        NotificationOutboxEvent.Bind(notification, outbox);
        await dbContext.NotificationOutboxes.AddAsync(outbox, cancellationToken);
        return true;
    }
}
