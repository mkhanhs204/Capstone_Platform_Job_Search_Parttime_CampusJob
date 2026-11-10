namespace CampusJob.Application.Abstractions.Persistence;

public interface INotificationBroadcastRepository
{
    Task<IReadOnlyList<string>> GetRecipientIdsAsync(string targetRole, string excludedUserId, CancellationToken cancellationToken = default);
}
