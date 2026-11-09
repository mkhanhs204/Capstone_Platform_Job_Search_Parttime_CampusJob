using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.Notifications.Commands.MarkNotificationAsRead;

public sealed record MarkNotificationAsReadCommand(long Id);

public class MarkNotificationAsReadHandler
{
    private readonly INotificationRepository _notificationRepository;
    private readonly ICurrentUser _currentUser;

    public MarkNotificationAsReadHandler(
        INotificationRepository notificationRepository,
        ICurrentUser currentUser)
    {
        _notificationRepository = notificationRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<bool>> HandleAsync(
        MarkNotificationAsReadCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var success = await _notificationRepository.MarkAsReadAsync(command.Id, userId, cancellationToken);
        if (!success)
            throw new AppException(ErrorCode.NotificationNotFound);

        return Result<bool>.Success(true);
    }
}
