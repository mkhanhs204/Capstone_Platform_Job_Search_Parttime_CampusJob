using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Notifications.Commands.DeviceTokens;
using CampusJob.Application.Features.Notifications.Commands.MarkAllNotificationsAsRead;
using CampusJob.Application.Features.Notifications.Commands.MarkNotificationAsRead;
using CampusJob.Application.Features.Notifications.DTOs;
using CampusJob.Application.Features.Notifications.Queries.GetNotifications;
using CampusJob.Application.Features.Notifications.Queries.GetUnreadNotificationCount;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly GetNotificationsHandler _getNotificationsHandler;
    private readonly GetUnreadNotificationCountHandler _getUnreadCountHandler;
    private readonly MarkNotificationAsReadHandler _markReadHandler;
    private readonly MarkAllNotificationsAsReadHandler _markAllReadHandler;

    public NotificationsController(
        GetNotificationsHandler getNotificationsHandler,
        GetUnreadNotificationCountHandler getUnreadCountHandler,
        MarkNotificationAsReadHandler markReadHandler,
        MarkAllNotificationsAsReadHandler markAllReadHandler)
    {
        _getNotificationsHandler = getNotificationsHandler;
        _getUnreadCountHandler = getUnreadCountHandler;
        _markReadHandler = markReadHandler;
        _markAllReadHandler = markAllReadHandler;
    }

    /// <summary>
    /// Lấy danh sách thông báo của người dùng hiện tại (hỗ trợ phân trang và lọc theo trạng thái đọc/chưa đọc) (UC-13).
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<PaginatedResult<NotificationDto>>> GetNotifications(
        [FromQuery] bool? isRead,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _getNotificationsHandler.HandleAsync(
            new GetNotificationsQuery(isRead, pageNumber, pageSize),
            cancellationToken);

        return Ok(result.Value);
    }

    /// <summary>
    /// Đếm số lượng thông báo chưa đọc của người dùng hiện tại để hiển thị badge chuông (UC-13).
    /// </summary>
    [HttpGet("unread-count")]
    public async Task<ActionResult<UnreadNotificationCountDto>> GetUnreadCount(
        CancellationToken cancellationToken = default)
    {
        var result = await _getUnreadCountHandler.HandleAsync(
            new GetUnreadNotificationCountQuery(),
            cancellationToken);

        return Ok(result.Value);
    }

    /// <summary>
    /// Đánh dấu một thông báo cụ thể là đã đọc (UC-13).
    /// </summary>
    [HttpPost("{id:long}/mark-read")]
    public async Task<ActionResult> MarkAsRead(
        [FromRoute] long id,
        CancellationToken cancellationToken = default)
    {
        await _markReadHandler.HandleAsync(
            new MarkNotificationAsReadCommand(id),
            cancellationToken);

        return Ok(new { success = true, id });
    }

    /// <summary>
    /// Đánh dấu tất cả thông báo của người dùng hiện tại là đã đọc (UC-13).
    /// </summary>
    [HttpPost("mark-all-read")]
    public async Task<ActionResult> MarkAllAsRead(
        CancellationToken cancellationToken = default)
    {
        var result = await _markAllReadHandler.HandleAsync(
            new MarkAllNotificationsAsReadCommand(),
            cancellationToken);

        return Ok(new { success = true, updatedCount = result.Value });
    }

    /// <summary>
    /// Đăng ký hoặc cập nhật FCM device token cho thiết bị hiện tại để nhận Push Notification.
    /// </summary>
    [HttpPost("devices")]
    public async Task<ActionResult> RegisterDeviceToken(
        [FromServices] RegisterDeviceTokenHandler handler,
        [FromBody] RegisterDeviceTokenCommand command,
        CancellationToken cancellationToken = default)
    {
        await handler.HandleAsync(command, cancellationToken);
        return Ok(new { success = true });
    }

    /// <summary>
    /// Huỷ đăng ký FCM device token khi đăng xuất để tránh gửi nhầm thông báo sang tài khoản khác.
    /// </summary>
    [HttpDelete("devices")]
    public async Task<ActionResult> UnregisterDeviceToken(
        [FromServices] UnregisterDeviceTokenHandler handler,
        [FromQuery] string? deviceToken = null,
        [FromBody] UnregisterDeviceTokenCommand? command = null,
        CancellationToken cancellationToken = default)
    {
        var token = !string.IsNullOrWhiteSpace(command?.DeviceToken) ? command!.DeviceToken : deviceToken ?? string.Empty;
        await handler.HandleAsync(new UnregisterDeviceTokenCommand(token), cancellationToken);
        return Ok(new { success = true });
    }
}
