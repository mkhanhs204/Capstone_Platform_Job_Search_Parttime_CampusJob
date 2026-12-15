using System.Text.Json;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Domain.Common;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Events;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CampusJob.Infrastructure.Persistence.Transactions;

internal sealed class AiModerationWarnings(CampusJobDbContext db, IServiceScopeFactory? scopes)
{
    private readonly List<(Notification Message, User Author, bool Locked)> _pending = [];

    public async Task StageAsync(BaseEntity<long> content, AiModerationWarning warning, CancellationToken token)
    {
        var id = content.Id;
        var (userId, key, label, url) = content switch
        {
            Post post => (post.UserId, AiModerationWarning.PostKey(id), $"Bài viết #{id}", $"/community?postId={id}"),
            Job job => (job.RecruiterId, AiModerationWarning.JobKey(id), $"Tin tuyển dụng \"{job.Title}\"", $"/r/job/{id}"),
            _ => throw new ArgumentException("Expected a post or a job.", nameof(content))
        };

        // The unique source_event_key also prevents two concurrent reviews charging the same item.
        if (await db.Notifications.AnyAsync(n => n.SourceEventKey == key, token))
            return;

        var author = await db.Users.AsTracking().SingleAsync(u => u.Id == userId, token);
        var locked = author.RecordWarning(warning.OccurredOnUtc);
        var count = author.WarningCount;
        var consequence = locked
            ? "Tài khoản của bạn đã bị khóa do đủ số lần cảnh cáo."
            : $"Sau mỗi 3 ngày không có cảnh cáo mới, số lần cảnh cáo giảm 1. Tài khoản sẽ bị khóa khi đủ {User.MaxWarnings} lần cảnh cáo.";
        var message = new Notification
        {
            UserId = userId,
            SourceEventKey = key,
            SourceEventType = "AI_MODERATION_WARNING",
            NotificationType = content is Job ? "JOB_MODERATION" : "COMMUNITY_POST_MODERATION",
            Title = $"Cảnh cáo vi phạm lần {count}/{User.MaxWarnings}",
            Content = $"{label} vi phạm quy tắc nội dung. {warning.Reason} {consequence}",
            CreatedAtUtc = warning.OccurredOnUtc,
            Payload = JsonSerializer.Serialize(new
            {
                target = content is Job ? "job" : "post",
                targetUrl = url,
                jobId = content is Job ? (long?)id : null,
                postId = content is Post ? (long?)id : null,
                reason = warning.Reason,
                ruleIds = warning.RuleIds,
                warningCount = count,
                maxWarnings = User.MaxWarnings,
                accountLocked = locked
            })
        };
        db.Notifications.Add(message);
        _pending.Add((message, author, locked));
    }

    public void Clear() => _pending.Clear();

    public async Task PublishAsync()
    {
        if (_pending.Count == 0) return;
        var committed = _pending.ToArray();
        Clear();
        if (scopes is null) return;

        using var scope = scopes.CreateScope();
        var services = scope.ServiceProvider;
        var logger = services.GetRequiredService<ILogger<AiModerationWarnings>>();
        foreach (var (message, author, locked) in committed)
        {
            await ModerationNotificationService.SendRealtimeSafelyAsync(
                services.GetService<IRealtimeNotifier>(), author.Id, message,
                JsonSerializer.Deserialize<JsonElement>(message.Payload!), logger, CancellationToken.None);
            if (!locked) continue;

            try
            {
                var sessions = services.GetRequiredService<IAuthSessionService>();
                await sessions.IncrementUserAuthVersionAsync(author.Id);
                await sessions.RevokeAllUserSessionsAsync(author.Id);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not revoke sessions for blocked user {UserId}", author.Id);
            }
            await services.GetRequiredService<IModerationNotificationService>().NotifyUserAccountStatusChangedAsync(
                author.Id, author.Email, author.FullName ?? author.Username, AccountStatus.Blocked, message.Content);
        }
    }
}
