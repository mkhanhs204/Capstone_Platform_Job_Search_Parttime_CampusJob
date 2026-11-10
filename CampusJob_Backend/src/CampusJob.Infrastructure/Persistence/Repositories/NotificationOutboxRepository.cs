using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Notifications;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class NotificationOutboxRepository(CampusJobDbContext dbContext) : INotificationOutboxRepository
{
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
