using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface INotificationBroadcastRepository
{
    Task<IReadOnlyList<string>> GetRecipientIdsAsync(string targetRole, string excludedUserId, CancellationToken cancellationToken = default);
    Task AddNotificationsAsync(IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken = default);
}
