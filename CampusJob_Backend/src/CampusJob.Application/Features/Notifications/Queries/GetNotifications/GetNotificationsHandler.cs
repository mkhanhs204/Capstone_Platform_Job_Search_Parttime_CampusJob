using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Notifications.DTOs;

namespace CampusJob.Application.Features.Notifications.Queries.GetNotifications;

public sealed record GetNotificationsQuery(
    bool? IsRead = null,
    int PageNumber = 1,
    int PageSize = 20
);

public class GetNotificationsHandler
{
    private readonly INotificationRepository _notificationRepository;
    private readonly ICurrentUser _currentUser;

    public GetNotificationsHandler(
        INotificationRepository notificationRepository,
        ICurrentUser currentUser)
    {
        _notificationRepository = notificationRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<PaginatedResult<NotificationDto>>> HandleAsync(
        GetNotificationsQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var pageNumber = query.PageNumber <= 0 ? 1 : query.PageNumber;
        var pageSize = query.PageSize <= 0 ? 20 : Math.Min(query.PageSize, 100);

        var (items, totalCount) = await _notificationRepository.GetUserNotificationsPagedAsync(
            userId,
            query.IsRead,
            pageNumber,
            pageSize,
            cancellationToken);

        var dtos = items.Select(n => new NotificationDto(
            n.Id,
            n.NotificationType,
            n.Title,
            n.Content,
            n.IsRead,
            DateTime.SpecifyKind(n.CreatedAtUtc, DateTimeKind.Utc),
            ResolvePayload(n)
        )).ToList();

        var paginated = new PaginatedResult<NotificationDto>(dtos, totalCount, pageNumber, pageSize);
        return Result<PaginatedResult<NotificationDto>>.Success(paginated);
    }
    private static string? ResolvePayload(CampusJob.Domain.Entities.Notification notice)
    {
        if (!string.IsNullOrWhiteSpace(notice.Payload) || notice.NotificationType != "JOB_MODERATION")
            return notice.Payload;

        // Legacy manager notifications have no JSON payload, but the producer stored a versioned key.
        var parts = notice.SourceEventKey?.Split(':');
        if (parts is not ["JOB_MOD", var rawId, "PENDING" or "UPDATED", var recipient, var version] ||
            recipient != notice.UserId || !Guid.TryParseExact(version, "N", out _) ||
            !long.TryParse(rawId, out var jobId) || jobId <= 0)
            return null;

        return System.Text.Json.JsonSerializer.Serialize(new { jobId, target = "job", targetUrl = $"/manager/jobs?jobId={jobId}" });
    }
}
