using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface INotificationRepository
{
    Task<(IReadOnlyCollection<Notification> Items, int TotalCount)> GetUserNotificationsPagedAsync(
        string userId,
        bool? isRead,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<int> GetUnreadCountAsync(
        string userId,
        CancellationToken cancellationToken = default);

    Task<Notification?> GetByIdAndUserIdAsync(
        long id,
        string userId,
        CancellationToken cancellationToken = default);

    Task<bool> MarkAsReadAsync(
        long id,
        string userId,
        CancellationToken cancellationToken = default);

    Task<int> MarkAllAsReadAsync(
        string userId,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        long id,
        string userId,
        CancellationToken cancellationToken = default);
}
