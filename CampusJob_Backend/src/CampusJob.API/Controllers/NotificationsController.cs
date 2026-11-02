using System.Security.Claims;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Domain.Entities;
using CampusJob.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class NotificationsController : ControllerBase
{
    private readonly CampusJobDbContext _db;
    private readonly ICurrentUser _currentUser;

    public NotificationsController(CampusJobDbContext db, ICurrentUser currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    [HttpGet]
    public async Task<IActionResult> GetNotifications([FromQuery] string? userId, CancellationToken cancellationToken)
    {
        var effectiveUserId = ResolveUserId(userId);
        if (string.IsNullOrEmpty(effectiveUserId))
        {
            return Ok(new { Items = Array.Empty<object>(), UnreadCount = 0 });
        }

        var items = await _db.Notifications.AsNoTracking()
            .Where(n => n.UserId == effectiveUserId)
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(50)
            .Select(n => new
            {
                Id = n.Id,
                Title = n.Title,
                Content = n.Content,
                NotificationType = n.NotificationType,
                IsRead = n.IsRead,
                CreatedAtUtc = n.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var unreadCount = await _db.Notifications.AsNoTracking()
            .CountAsync(n => n.UserId == effectiveUserId && !n.IsRead, cancellationToken);

        return Ok(new { Items = items, UnreadCount = unreadCount });
    }

    [HttpPost("{id:long}/mark-read")]
    public async Task<IActionResult> MarkAsRead(long id, [FromQuery] string? userId, CancellationToken cancellationToken)
    {
        var effectiveUserId = ResolveUserId(userId);

        var query = _db.Notifications.Where(n => n.Id == id);
        if (!string.IsNullOrEmpty(effectiveUserId))
        {
            query = query.Where(n => n.UserId == effectiveUserId);
        }

        var notification = await query.FirstOrDefaultAsync(cancellationToken);
        if (notification == null)
        {
            return NotFound(new { Message = "Không tìm thấy thông báo." });
        }

        notification.MarkAsRead();
        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new { Id = id, IsRead = true });
    }

    [HttpPost("mark-all-read")]
    public async Task<IActionResult> MarkAllRead([FromQuery] string? userId, CancellationToken cancellationToken)
    {
        var effectiveUserId = ResolveUserId(userId);
        if (string.IsNullOrEmpty(effectiveUserId))
        {
            return BadRequest(new { Message = "Không xác định được danh tính người dùng." });
        }

        var affected = await _db.Notifications
            .Where(n => n.UserId == effectiveUserId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), cancellationToken);

        return Ok(new { Success = true, AffectedCount = affected });
    }

    private string? ResolveUserId(string? fallbackUserId)
    {
        if (!string.IsNullOrEmpty(_currentUser.UserId))
            return _currentUser.UserId;

        var claimId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value
            ?? User.FindFirst("userId")?.Value;

        if (!string.IsNullOrEmpty(claimId))
            return claimId;

        return fallbackUserId;
    }
}
