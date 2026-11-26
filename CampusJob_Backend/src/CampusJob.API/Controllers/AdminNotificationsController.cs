using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Features.Notifications.Commands.BroadcastNotification;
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
    private readonly BroadcastNotificationHandler _broadcastHandler;
    private readonly ICurrentUser _currentUser;

    public AdminNotificationsController(
        CampusJobDbContext db,
        BroadcastNotificationHandler broadcastHandler,
        ICurrentUser currentUser)
    {
        _db = db;
        _broadcastHandler = broadcastHandler;
        _currentUser = currentUser;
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
        var rawItems = await _db.Notifications.AsNoTracking()
            .Where(n => n.SourceEventType == "SYSTEM_ANNOUNCEMENT"
                     || n.SourceEventType == "SYSTEM_BROADCAST"
                     || (n.SourceEventKey != null && (n.SourceEventKey.StartsWith("BROADCAST:") || n.SourceEventKey.StartsWith("evt-broadcast-")))
                     || n.NotificationType == "BROADCAST")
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

        var items = rawItems.Select(x => new
        {
            x.Id,
            x.Title,
            x.Content,
            x.NotificationType,
            CreatedAtUtc = DateTime.SpecifyKind(x.CreatedAtUtc, DateTimeKind.Utc),
            x.RecipientCount,
            x.ReadCount
        }).ToList();

        return Ok(items);
    }

    [HttpPost("broadcast")]
    public async Task<IActionResult> Broadcast(
        [FromBody] BroadcastNotificationCommand command,
        CancellationToken cancellationToken = default)
    {
        var result = await _broadcastHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }

    private IQueryable<User> GetTargetUsersQuery(string targetRole)
    {
        targetRole = NotificationBroadcastRules.NormalizeTargetRole(targetRole);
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
