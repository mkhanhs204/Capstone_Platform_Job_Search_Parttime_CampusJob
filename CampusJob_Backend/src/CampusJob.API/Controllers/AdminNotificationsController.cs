using System.ComponentModel.DataAnnotations;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/admin/notifications")]
[Authorize(Policy = "AdminOnly")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class AdminNotificationsController : ControllerBase
{
    private readonly CampusJobDbContext _db;
    private readonly IRealtimeNotifier _notifier;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<AdminNotificationsController> _logger;

    public AdminNotificationsController(
        CampusJobDbContext db,
        IRealtimeNotifier notifier,
        ICurrentUser currentUser,
        ILogger<AdminNotificationsController> logger)
    {
        _db = db;
        _notifier = notifier;
        _currentUser = currentUser;
        _logger = logger;
    }

    [HttpGet("recipient-count")]
    public async Task<IActionResult> GetRecipientCount(
        [FromQuery] string targetRole = "ALL",
        CancellationToken cancellationToken = default)
    {
        var count = await GetTargetUsersQuery(targetRole).CountAsync(cancellationToken);
        return Ok(new { TargetRole = targetRole, Count = count });
    }

    [HttpGet]
    public async Task<IActionResult> GetBroadcastHistory(CancellationToken cancellationToken = default)
    {
        var items = await _db.Notifications.AsNoTracking()
            .GroupBy(n => new { n.Title, n.Content, n.NotificationType, n.CreatedAtUtc })
            .OrderByDescending(g => g.Key.CreatedAtUtc)
            .Take(50)
            .Select(g => new
            {
                Id = g.Max(x => x.Id),
                Title = g.Key.Title,
                Content = g.Key.Content,
                NotificationType = g.Key.NotificationType,
                CreatedAtUtc = g.Key.CreatedAtUtc,
                RecipientCount = g.Count(),
                ReadCount = g.Count(x => x.IsRead)
            })
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [HttpPost("broadcast")]
    public async Task<IActionResult> Broadcast(
        [FromBody] CreateBroadcastNotificationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request == null)
            return BadRequest(new { Message = "Dữ liệu thông báo không hợp lệ." });

        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length < 3)
            return BadRequest(new { Message = "Tiêu đề thông báo phải có ít nhất 3 ký tự." });

        if (string.IsNullOrWhiteSpace(request.Content) || request.Content.Trim().Length < 5)
            return BadRequest(new { Message = "Nội dung thông báo phải có ít nhất 5 ký tự." });

        var targetRole = string.IsNullOrWhiteSpace(request.TargetRole) ? "ALL" : request.TargetRole.Trim().ToUpperInvariant();
        var notifType = string.IsNullOrWhiteSpace(request.NotificationType) ? "SYSTEM" : request.NotificationType.Trim().ToUpperInvariant();

        var userIds = await GetTargetUsersQuery(targetRole)
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

        if (userIds.Count == 0)
        {
            return BadRequest(new { Message = "Không tìm thấy người dùng phù hợp với nhóm đối tượng đã chọn." });
        }

        var now = DateTime.UtcNow;
        var cleanTitle = request.Title.Trim();
        var cleanContent = request.Content.Trim();

        var notifications = userIds.Select(uid => new Notification
        {
            UserId = uid,
            NotificationType = notifType,
            Title = cleanTitle,
            Content = cleanContent,
            IsRead = false,
            CreatedAtUtc = now
        }).ToList();

        await _db.Notifications.AddRangeAsync(notifications, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        // Realtime notification broadcast
        await _notifier.BroadcastNotificationAsync(
            cleanTitle,
            cleanContent,
            new
            {
                notificationType = notifType,
                targetRole = targetRole,
                totalSent = notifications.Count,
                createdAtUtc = now
            },
            cancellationToken);

        _logger.LogInformation(
            "Admin {AdminId} broadcast notification '{Title}' to {Count} users in group {TargetRole}.",
            _currentUser.UserId ?? "Unknown", cleanTitle, notifications.Count, targetRole);

        return Ok(new
        {
            Success = true,
            TotalSent = notifications.Count,
            Title = cleanTitle,
            NotificationType = notifType,
            TargetRole = targetRole,
            CreatedAtUtc = now
        });
    }

    private IQueryable<User> GetTargetUsersQuery(string targetRole)
    {
        var query = _db.Users.AsNoTracking()
            .Where(u => u.AccountStatus == AccountStatus.Active || u.AccountStatus == AccountStatus.PendingVerification);

        // Always exclude Admins from receiving broadcast notifications (Admins broadcast announcements to users)
        query = query.Where(u => u.Role.Name != "ADMIN");

        var currentAdminId = _currentUser.UserId;
        if (!string.IsNullOrEmpty(currentAdminId))
        {
            query = query.Where(u => u.Id != currentAdminId);
        }

        return targetRole switch
        {
            "JOBSEEKER" => query.Where(u => u.Role.Name == "JOBSEEKER"),
            "RECRUITER" => query.Where(u => u.Role.Name == "RECRUITER"),
            "MANAGER" => query.Where(u => u.Role.Name == "MANAGER"),
            _ => query
        };
    }
}

public sealed class CreateBroadcastNotificationRequest
{
    [Required]
    [MaxLength(255)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(5000)]
    public string Content { get; set; } = string.Empty;

    public string NotificationType { get; set; } = "SYSTEM";

    public string TargetRole { get; set; } = "ALL";
}
