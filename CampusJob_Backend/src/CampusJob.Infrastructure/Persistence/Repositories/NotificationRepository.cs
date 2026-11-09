using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class NotificationRepository : INotificationRepository, INotificationBroadcastRepository
{
    private readonly CampusJobDbContext _dbContext;

    public NotificationRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<string>> GetRecipientIdsAsync(string targetRole, string excludedUserId, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Users.AsNoTracking().Where(user => user.Id != excludedUserId
            && user.Role.Name != "ADMIN"
            && (user.AccountStatus == AccountStatus.Active || user.AccountStatus == AccountStatus.PendingVerification));
        if (targetRole != "ALL") query = query.Where(user => user.Role.Name == targetRole);
        return await query.Select(user => user.Id).ToListAsync(cancellationToken);
    }

    public Task AddNotificationsAsync(IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken = default) =>
        _dbContext.Notifications.AddRangeAsync(notifications, cancellationToken);

    public async Task<(IReadOnlyCollection<Notification> Items, int TotalCount)> GetUserNotificationsPagedAsync(
        string userId,
        bool? isRead,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId);

        if (isRead.HasValue)
        {
            query = query.Where(n => n.IsRead == isRead.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(n => n.CreatedAtUtc)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<int> GetUnreadCountAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .CountAsync(cancellationToken);
    }

    public async Task<Notification?> GetByIdAndUserIdAsync(
        long id,
        string userId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Notifications
            .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId, cancellationToken);
    }

    public async Task<bool> MarkAsReadAsync(
        long id,
        string userId,
        CancellationToken cancellationToken = default)
    {
        var notification = await _dbContext.Notifications
            .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId, cancellationToken);

        if (notification == null)
            return false;

        if (!notification.IsRead)
        {
            notification.MarkAsRead();
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return true;
    }

    public async Task<int> MarkAllAsReadAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        var unreadNotifications = await _dbContext.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ToListAsync(cancellationToken);

        if (unreadNotifications.Count == 0)
            return 0;

        foreach (var notif in unreadNotifications)
        {
            notif.MarkAsRead();
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return unreadNotifications.Count;
    }

    public async Task<bool> DeleteAsync(
        long id,
        string userId,
        CancellationToken cancellationToken = default)
    {
        var notification = await _dbContext.Notifications
            .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId, cancellationToken);

        if (notification == null)
            return false;

        _dbContext.Notifications.Remove(notification);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
