using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Application.Features.Notifications.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.BackgroundJobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class ModerationNotificationService : IModerationNotificationService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ModerationNotificationService> _logger;

    public ModerationNotificationService(
        IServiceScopeFactory scopeFactory,
        ILogger<ModerationNotificationService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    private static string CleanSnippet(string? input, int maxLength = 70)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var text = Regex.Replace(input, "<.*?>", " ");
        text = WebUtility.HtmlDecode(text);
        text = Regex.Replace(text, @"\s+", " ").Trim();
        if (text.Length > maxLength)
            text = text[..(maxLength - 3)] + "...";
        return text;
    }

    private static async Task SendRealtimeSafelyAsync(
        IRealtimeNotifier? notifier,
        string userId,
        Notification notification,
        object? payload,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (notifier is null) return;
        try
        {
            await notifier.SendNotificationToUserAsync(
                userId,
                new RealtimeNotificationEvent(
                    Guid.NewGuid().ToString("N"),
                    notification.Id,
                    notification.NotificationType,
                    notification.Title,
                    notification.Content,
                    notification.CreatedAtUtc,
                    payload),
                cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể gửi realtime notification tới user {UserId}", userId);
        }
    }

    public async Task NotifyManagersPendingJobAsync(long jobId, string jobTitle, CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var notifier = scope.ServiceProvider.GetService<IRealtimeNotifier>();

            var managerIds = await context.Users
                .AsNoTracking()
                .Where(u => (u.Role.Name == "MANAGER" || u.Role.Name == "ADMIN") && u.AccountStatus == AccountStatus.Active)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);

            if (managerIds.Count == 0) return;

            var version = await context.Jobs.AsNoTracking().Where(j => j.Id == jobId).Select(j => (Guid?)j.Version).SingleOrDefaultAsync(cancellationToken);
            if (!version.HasValue) return;
            var now = DateTime.UtcNow;
            var cleanTitle = (jobTitle ?? "").Trim();
            var title = "Tin tuyển dụng mới cần kiểm duyệt";
            var content = $"Nhà tuyển dụng vừa gửi tin \"{cleanTitle}\". Vui lòng kiểm tra và phê duyệt nội dung.";

            var notifications = managerIds.Select(uid => new Notification
            {
                UserId = uid,
                NotificationType = "JOB_MODERATION",
                Title = title,
                Content = content,
                IsRead = false,
                CreatedAtUtc = now,
                SourceEventType = "JOB_PENDING",
                SourceEventKey = $"JOB_MOD:{jobId}:PENDING:{uid}:{version.Value:N}"
            }).ToList();

            var keys = notifications.Select(n => n.SourceEventKey).ToArray();
            var existing = await context.Notifications.AsNoTracking().Where(n => keys.Contains(n.SourceEventKey)).Select(n => n.SourceEventKey).ToArrayAsync(cancellationToken);
            notifications = notifications.Where(n => !existing.Contains(n.SourceEventKey)).ToList();
            if (notifications.Count == 0) return;
            await context.Notifications.AddRangeAsync(notifications, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            foreach (var n in notifications)
            {
                await SendRealtimeSafelyAsync(notifier, n.UserId, n, new { jobId, target = "job", status = "PENDING" }, _logger, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi gửi thông báo tin tuyển dụng mới #{JobId} tới Managers", jobId);
        }
    }

    public async Task NotifyManagersJobUpdatedByRecruiterAsync(
        long jobId,
        string jobTitle,
        JobAiModerationStatus aiStatus,
        JobManagerModerationStatus managerStatus,
        JobManagerModerationStatus previousModerationStatus,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var notifier = scope.ServiceProvider.GetService<IRealtimeNotifier>();

            var managerIds = await context.Users
                .AsNoTracking()
                .Where(u => (u.Role.Name == "MANAGER" || u.Role.Name == "ADMIN") && u.AccountStatus == AccountStatus.Active)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);

            if (managerIds.Count == 0) return;

            var version = await context.Jobs.AsNoTracking().Where(j => j.Id == jobId).Select(j => (Guid?)j.Version).SingleOrDefaultAsync(cancellationToken);
            if (!version.HasValue) return;

            var now = DateTime.UtcNow;
            var cleanTitle = (jobTitle ?? "").Trim();

            string title;
            string content;
            string statusStr;

            if (managerStatus == JobManagerModerationStatus.NotRequired || aiStatus == JobAiModerationStatus.Approved)
            {
                title = "Tin tuyển dụng vi phạm đã được NTD sửa sạch (AI tự động duyệt)";
                content = $"Nhà tuyển dụng đã cập nhật lại tin #{jobId} (\"{cleanTitle}\"). AI đã quét lại và phê duyệt an toàn (không còn vi phạm). Tin đã được tự động mở công khai.";
                statusStr = "AUTO_APPROVED";
            }
            else if (aiStatus == JobAiModerationStatus.Rejected)
            {
                title = "Tin tuyển dụng cập nhật lại bị AI từ chối chặn trực tiếp";
                content = $"Nhà tuyển dụng đã cập nhật lại tin #{jobId} (\"{cleanTitle}\"), tuy nhiên AI đã chặn trực tiếp do vi phạm nghiêm trọng.";
                statusStr = "REJECTED";
            }
            else // Pending / Flagged
            {
                title = "Tin tuyển dụng sửa lại cần Quản lý duyệt lại";
                content = $"Nhà tuyển dụng đã cập nhật lại tin #{jobId} (\"{cleanTitle}\") sau khi có yêu cầu xử lý vi phạm, nhưng AI vẫn phát hiện dấu hiệu vi phạm. Tin đang chờ Quản lý kiểm duyệt lại.";
                statusStr = "PENDING";
            }

            var notifications = managerIds.Select(uid => new Notification
            {
                UserId = uid,
                NotificationType = "JOB_MODERATION",
                Title = title,
                Content = content,
                IsRead = false,
                CreatedAtUtc = now,
                SourceEventType = "JOB_UPDATED_MODERATION",
                SourceEventKey = $"JOB_MOD:{jobId}:UPDATED:{uid}:{version.Value:N}"
            }).ToList();

            var keys = notifications.Select(n => n.SourceEventKey).ToArray();
            var existing = await context.Notifications.AsNoTracking().Where(n => keys.Contains(n.SourceEventKey)).Select(n => n.SourceEventKey).ToArrayAsync(cancellationToken);
            notifications = notifications.Where(n => !existing.Contains(n.SourceEventKey)).ToList();
            if (notifications.Count == 0) return;
            await context.Notifications.AddRangeAsync(notifications, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            foreach (var n in notifications)
            {
                await SendRealtimeSafelyAsync(notifier, n.UserId, n, new { jobId, target = "job", status = statusStr, aiStatus = aiStatus.ToString(), managerStatus = managerStatus.ToString() }, _logger, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi gửi thông báo tin tuyển dụng cập nhật lại #{JobId} tới Managers", jobId);
        }
    }

    public async Task NotifyRecruiterJobPendingReviewAsync(string recruiterId, long jobId, string jobTitle, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(recruiterId)) return;

            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var notifier = scope.ServiceProvider.GetService<IRealtimeNotifier>();

            var version = await context.Jobs.AsNoTracking().Where(j => j.Id == jobId).Select(j => (Guid?)j.Version).SingleOrDefaultAsync(cancellationToken);
            if (!version.HasValue) return;
            var now = DateTime.UtcNow;
            var cleanTitle = (jobTitle ?? "").Trim();
            var title = "Tin tuyển dụng đang chờ kiểm duyệt";
            var content = $"Tin tuyển dụng \"{cleanTitle}\" của bạn đã được ghi nhận và đang trong hàng đợi chờ Quản lý kiểm duyệt trước khi hiển thị công khai.";

            var notification = new Notification
            {
                UserId = recruiterId,
                NotificationType = "JOB_MODERATION",
                Title = title,
                Content = content,
                IsRead = false,
                CreatedAtUtc = now,
                SourceEventType = "JOB_PENDING_RECRUITER",
                SourceEventKey = $"JOB_MOD:{jobId}:PENDING:RECRUITER:{recruiterId}:{version.Value:N}"
            };

            if (await context.Notifications.AsNoTracking().AnyAsync(n => n.SourceEventKey == notification.SourceEventKey, cancellationToken)) return;
            await context.Notifications.AddAsync(notification, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            await SendRealtimeSafelyAsync(notifier, recruiterId, notification, new { jobId, target = "job", status = "PENDING" }, _logger, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi gửi thông báo tin tuyển dụng #{JobId} đang chờ duyệt tới Recruiter {RecruiterId}", jobId, recruiterId);
        }
    }

    public async Task NotifyManagersPendingPostAsync(long postId, string contentSnippet, CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var notifier = scope.ServiceProvider.GetService<IRealtimeNotifier>();

            var managerIds = await context.Users
                .AsNoTracking()
                .Where(u => (u.Role.Name == "MANAGER" || u.Role.Name == "ADMIN") && u.AccountStatus == AccountStatus.Active)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);

            if (managerIds.Count == 0) return;

            var now = DateTime.UtcNow;
            var snippet = CleanSnippet(contentSnippet);
            var title = "Bài viết cộng đồng mới cần kiểm duyệt";
            var content = string.IsNullOrWhiteSpace(snippet)
                ? "Có bài viết cộng đồng mới trong hàng đợi chờ Quản lý kiểm duyệt."
                : $"Có bài viết mới trong hàng chờ duyệt: \"{snippet}\".";

            var notifications = managerIds.Select(uid => new Notification
            {
                UserId = uid,
                NotificationType = "COMMUNITY_POST_MODERATION",
                Title = title,
                Content = content,
                IsRead = false,
                CreatedAtUtc = now,
                SourceEventType = "POST_PENDING",
                SourceEventKey = $"POST_MOD:{postId}:PENDING:{uid}:{now.Ticks}"
            }).ToList();

            await context.Notifications.AddRangeAsync(notifications, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            foreach (var n in notifications)
            {
                await SendRealtimeSafelyAsync(notifier, n.UserId, n, new { postId, target = "post", status = "PENDING" }, _logger, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi gửi thông báo bài viết mới #{PostId} tới Managers", postId);
        }
    }

    public async Task NotifyManagersPostUpdatedByAuthorAsync(
        long postId,
        string contentSnippet,
        PostModerationStatus aiDecisionStatus,
        PostModerationStatus effectiveStatus,
        bool isHidden,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var notifier = scope.ServiceProvider.GetService<IRealtimeNotifier>();

            var managerIds = await context.Users
                .AsNoTracking()
                .Where(u => (u.Role.Name == "MANAGER" || u.Role.Name == "ADMIN") && u.AccountStatus == AccountStatus.Active)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);

            if (managerIds.Count == 0) return;

            var now = DateTime.UtcNow;
            var snippet = CleanSnippet(contentSnippet);
            var snippetPart = string.IsNullOrWhiteSpace(snippet) ? "" : $" (\"{snippet}\")";

            string title;
            string content;
            string statusStr;

            if (aiDecisionStatus is PostModerationStatus.Passed or PostModerationStatus.NotAnalyzed)
            {
                if (!isHidden)
                {
                    title = "Bài viết vi phạm đã được tác giả sửa sạch (AI tự động duyệt)";
                    content = $"Tác giả đã cập nhật lại bài viết #{postId}{snippetPart}. AI đã quét lại và chấp nhận an toàn.";
                    statusStr = "AUTO_APPROVED";
                }
                else
                {
                    title = "Bài viết chờ duyệt đã được tác giả sửa sạch (AI đánh giá an toàn)";
                    content = $"Tác giả đã cập nhật lại bài viết #{postId}{snippetPart}. AI quét lại không còn phát hiện vi phạm. Bài viết vẫn đang giữ ẩn chờ Quản lý xác nhận.";
                    statusStr = "AI_PASSED";
                }
            }
            else if (aiDecisionStatus == PostModerationStatus.Hidden)
            {
                title = "Bài viết cập nhật lại bị AI chặn/ẩn trực tiếp";
                content = $"Tác giả vừa chỉnh sửa bài viết #{postId}{snippetPart}, tuy nhiên AI phát hiện vi phạm nghiêm trọng và đã tự động chặn/ẩn bài viết.";
                statusStr = "HIDDEN";
            }
            else
            {
                title = "Bài viết sửa lại vẫn có vi phạm (Cần Quản lý duyệt lại)";
                content = $"Tác giả vừa chỉnh sửa bài viết #{postId}{snippetPart}, nhưng AI vẫn phát hiện dấu hiệu vi phạm. Vui lòng kiểm duyệt lại nội dung mới.";
                statusStr = "PENDING";
            }

            var notifications = managerIds.Select(uid => new Notification
            {
                UserId = uid,
                NotificationType = "COMMUNITY_POST_MODERATION",
                Title = title,
                Content = content,
                IsRead = false,
                CreatedAtUtc = now,
                SourceEventType = "POST_UPDATED_MODERATION",
                SourceEventKey = $"POST_MOD:{postId}:UPDATED:{uid}:{now.Ticks}"
            }).ToList();

            await context.Notifications.AddRangeAsync(notifications, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            foreach (var n in notifications)
            {
                await SendRealtimeSafelyAsync(
                    notifier,
                    n.UserId,
                    n,
                    new
                    {
                        postId,
                        target = "post",
                        status = statusStr,
                        aiStatus = aiDecisionStatus.ToString(),
                        moderationStatus = effectiveStatus.ToString(),
                        isHidden
                    },
                    _logger,
                    cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi gửi thông báo bài viết cập nhật lại #{PostId} tới Managers", postId);
        }
    }

    public async Task NotifyAuthorPostPendingReviewAsync(string authorId, long postId, string contentSnippet, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(authorId)) return;

            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var notifier = scope.ServiceProvider.GetService<IRealtimeNotifier>();

            var now = DateTime.UtcNow;
            var snippet = CleanSnippet(contentSnippet);
            var title = "Bài viết đang chờ kiểm duyệt";
            var content = string.IsNullOrWhiteSpace(snippet)
                ? "Bài viết của bạn đã được ghi nhận và đang trong hàng đợi chờ Quản lý kiểm duyệt trước khi hiển thị công khai."
                : $"Bài viết \"{snippet}\" của bạn đã được tiếp nhận và đang trong hàng đợi chờ Quản lý kiểm duyệt trước khi hiển thị công khai.";

            var notification = new Notification
            {
                UserId = authorId,
                NotificationType = "COMMUNITY_POST_MODERATION",
                Title = title,
                Content = content,
                IsRead = false,
                CreatedAtUtc = now,
                SourceEventType = "POST_PENDING_AUTHOR",
                SourceEventKey = $"POST_MOD:{postId}:PENDING:AUTHOR:{authorId}:{now.Ticks}"
            };

            await context.Notifications.AddAsync(notification, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            await SendRealtimeSafelyAsync(notifier, authorId, notification, new { postId, target = "post", status = "PENDING" }, _logger, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi gửi thông báo bài viết #{PostId} đang chờ duyệt tới tác giả {AuthorId}", postId, authorId);
        }
    }

    public async Task NotifyRecruiterJobModeratedAsync(
        string recruiterId,
        long jobId,
        string jobTitle,
        string decision,
        string? note,
        string? managerId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var notifier = scope.ServiceProvider.GetService<IRealtimeNotifier>();

            var dec = (decision ?? "").Trim().ToUpperInvariant();
            string title;
            string content;
            var reasonText = string.IsNullOrWhiteSpace(note) ? "Nội dung chưa phù hợp tiêu chuẩn kiểm duyệt." : note.Trim();

            if (dec == "APPROVED" || dec == "APPROVE")
            {
                title = "Tin tuyển dụng đã được phê duyệt";
                content = $"Tin tuyển dụng \"{jobTitle}\" của bạn đã được kiểm duyệt thành công và đang hiển thị công khai trên CampusJob.";
            }
            else if (dec == "REJECTED" || dec == "REJECT")
            {
                title = "Tin tuyển dụng bị từ chối kiểm duyệt";
                content = $"Tin tuyển dụng \"{jobTitle}\" của bạn đã bị từ chối kiểm duyệt. Lý do: {reasonText}";
            }
            else if (dec == "CHANGES_REQUESTED" || dec == "CHANGES")
            {
                title = "Yêu cầu chỉnh sửa tin tuyển dụng";
                content = $"Tin tuyển dụng \"{jobTitle}\" của bạn cần được chỉnh sửa trước khi đăng. Ghi chú từ người kiểm duyệt: {reasonText}";
            }
            else
            {
                return;
            }

            var now = DateTime.UtcNow;

            // 1. Gửi thông báo đến Nhà tuyển dụng (Người đăng)
            if (!string.IsNullOrWhiteSpace(recruiterId))
            {
                var recruiterNotification = new Notification
                {
                    UserId = recruiterId,
                    NotificationType = "JOB_MODERATION",
                    Title = title,
                    Content = content,
                    IsRead = false,
                    CreatedAtUtc = now,
                    SourceEventType = $"JOB_MOD_{dec}",
                    SourceEventKey = $"JOB_MOD:{jobId}:{dec}:{now.Ticks}"
                };

                await context.Notifications.AddAsync(recruiterNotification, cancellationToken);
                await context.SaveChangesAsync(cancellationToken);
                await SendRealtimeSafelyAsync(notifier, recruiterId, recruiterNotification, new { jobId, decision = dec }, _logger, cancellationToken);
            }

            // 2. Gửi thông báo xác nhận đến Quản lý thực hiện thao tác
            if (!string.IsNullOrWhiteSpace(managerId))
            {
                string mgrTitle = dec switch
                {
                    "APPROVED" or "APPROVE" => "Đã phê duyệt tin tuyển dụng",
                    "REJECTED" or "REJECT" => "Đã từ chối tin tuyển dụng",
                    _ => "Đã yêu cầu chỉnh sửa tin tuyển dụng"
                };
                string mgrContent = dec switch
                {
                    "APPROVED" or "APPROVE" => $"Bạn đã phê duyệt thành công tin tuyển dụng \"{jobTitle}\". Tin hiện đang hiển thị công khai.",
                    "REJECTED" or "REJECT" => $"Bạn đã từ chối tin tuyển dụng \"{jobTitle}\". Lý do: {reasonText}",
                    _ => $"Bạn đã gửi yêu cầu chỉnh sửa tin \"{jobTitle}\". Ghi chú: {reasonText}"
                };

                var mgrNotification = new Notification
                {
                    UserId = managerId,
                    NotificationType = "JOB_MODERATION",
                    Title = mgrTitle,
                    Content = mgrContent,
                    IsRead = false,
                    CreatedAtUtc = now,
                    SourceEventType = $"JOB_MOD_MGR_{dec}",
                    SourceEventKey = $"JOB_MOD:{jobId}:MGR_{dec}:{managerId}:{now.Ticks}"
                };

                await context.Notifications.AddAsync(mgrNotification, cancellationToken);

                // Đánh dấu các thông báo chờ duyệt trước đó của tin này là đã đọc
                var pendingNotifs = await context.Notifications
                    .Where(n => n.UserId == managerId && n.SourceEventType == "JOB_PENDING" && n.SourceEventKey != null && n.SourceEventKey.StartsWith($"JOB_MOD:{jobId}:PENDING:"))
                    .ToListAsync(cancellationToken);
                foreach (var pn in pendingNotifs)
                {
                    pn.IsRead = true;
                }

                await context.SaveChangesAsync(cancellationToken);
                await SendRealtimeSafelyAsync(notifier, managerId, mgrNotification, new { jobId, decision = dec, isManager = true }, _logger, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi gửi thông báo kết quả kiểm duyệt tin #{JobId} tới Recruiter {RecruiterId}", jobId, recruiterId);
        }
    }

    public async Task NotifyAuthorPostModeratedAsync(
        string authorId,
        long postId,
        string contentSnippet,
        bool isHidden,
        string? reason,
        string? managerId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var notifier = scope.ServiceProvider.GetService<IRealtimeNotifier>();

            var snippet = CleanSnippet(contentSnippet);
            string title;
            string content;
            var reasonText = string.IsNullOrWhiteSpace(reason) ? "Vi phạm tiêu chuẩn cộng đồng." : reason.Trim();

            if (!isHidden)
            {
                title = "Bài viết cộng đồng đã được phê duyệt";
                content = string.IsNullOrWhiteSpace(snippet)
                    ? "Bài viết của bạn đã được quản trị viên phê duyệt và hiển thị công khai trên cộng đồng CampusJob."
                    : $"Bài viết \"{snippet}\" của bạn đã được quản trị viên phê duyệt và hiển thị công khai trên cộng đồng CampusJob.";
            }
            else
            {
                title = "Bài viết cộng đồng đã bị ẩn / từ chối";
                content = string.IsNullOrWhiteSpace(snippet)
                    ? $"Bài viết của bạn đã bị ẩn do vi phạm quy định. Lý do: {reasonText}"
                    : $"Bài viết \"{snippet}\" của bạn đã bị ẩn do vi phạm quy định. Lý do: {reasonText}";
            }

            var now = DateTime.UtcNow;

            // 1. Gửi thông báo đến Tác giả bài viết (Người đăng)
            if (!string.IsNullOrWhiteSpace(authorId))
            {
                var authorNotification = new Notification
                {
                    UserId = authorId,
                    NotificationType = "COMMUNITY_POST_MODERATION",
                    Title = title,
                    Content = content,
                    IsRead = false,
                    CreatedAtUtc = now,
                    SourceEventType = isHidden ? "POST_MOD_HIDDEN" : "POST_MOD_APPROVED",
                    SourceEventKey = $"POST_MOD:{postId}:{(isHidden ? "HIDDEN" : "APPROVED")}:{now.Ticks}"
                };

                await context.Notifications.AddAsync(authorNotification, cancellationToken);
                await context.SaveChangesAsync(cancellationToken);
                await SendRealtimeSafelyAsync(notifier, authorId, authorNotification, new { postId, isHidden, reason }, _logger, cancellationToken);
            }

            // 2. Gửi thông báo xác nhận đến Quản lý thực hiện thao tác
            if (!string.IsNullOrWhiteSpace(managerId))
            {
                var mgrTitle = !isHidden ? "Đã phê duyệt bài viết cộng đồng" : "Đã ẩn bài viết cộng đồng vi phạm";
                var mgrContent = !isHidden
                    ? (string.IsNullOrWhiteSpace(snippet)
                        ? "Bạn đã phê duyệt thành công một bài viết cộng đồng. Bài viết hiện đang hiển thị công khai."
                        : $"Bạn đã phê duyệt thành công bài viết: \"{snippet}\". Bài viết hiện đang hiển thị công khai trên cộng đồng.")
                    : (string.IsNullOrWhiteSpace(snippet)
                        ? $"Bạn đã ẩn một bài viết cộng đồng vi phạm. Lý do: {reasonText}"
                        : $"Bạn đã ẩn bài viết: \"{snippet}\". Lý do: {reasonText}");

                var mgrNotification = new Notification
                {
                    UserId = managerId,
                    NotificationType = "COMMUNITY_POST_MODERATION",
                    Title = mgrTitle,
                    Content = mgrContent,
                    IsRead = false,
                    CreatedAtUtc = now,
                    SourceEventType = isHidden ? "POST_MOD_MGR_HIDDEN" : "POST_MOD_MGR_APPROVED",
                    SourceEventKey = $"POST_MOD:{postId}:MGR_{(isHidden ? "HIDDEN" : "APPROVED")}:{managerId}:{now.Ticks}"
                };

                await context.Notifications.AddAsync(mgrNotification, cancellationToken);

                // Đánh dấu các thông báo chờ duyệt trước đó của bài viết này là đã đọc cho Manager này
                var pendingNotifs = await context.Notifications
                    .Where(n => n.UserId == managerId && n.SourceEventType == "POST_PENDING" && n.SourceEventKey != null && n.SourceEventKey.StartsWith($"POST_MOD:{postId}:PENDING:"))
                    .ToListAsync(cancellationToken);
                foreach (var pn in pendingNotifs)
                {
                    pn.IsRead = true;
                }

                await context.SaveChangesAsync(cancellationToken);
                await SendRealtimeSafelyAsync(notifier, managerId, mgrNotification, new { postId, isHidden, isManager = true }, _logger, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi gửi thông báo kết quả kiểm duyệt bài viết #{PostId} tới Author {AuthorId}", postId, authorId);
        }
    }

    public async Task NotifyUserAccountStatusChangedAsync(
        string userId,
        string? recipientEmail,
        string? recipientName,
        AccountStatus newStatus,
        string reason,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId)) return;

        var reasonText = string.IsNullOrWhiteSpace(reason) ? "Theo quyết định từ quản trị viên hệ thống." : reason.Trim();
        var (title, content, badgeLabel) = newStatus switch
        {
            AccountStatus.Blocked => (
                "Tài khoản của bạn đã bị khóa",
                $"Tài khoản CampusJob của bạn đã bị khóa bởi quản trị viên. Lý do: {reasonText}",
                "TÀI KHOẢN BỊ KHÓA"
            ),
            AccountStatus.Suspended => (
                "Tài khoản của bạn đã bị tạm đình chỉ",
                $"Tài khoản CampusJob của bạn đang bị tạm đình chỉ hoạt động. Lý do: {reasonText}",
                "TẠM ĐÌNH CHỈ"
            ),
            AccountStatus.Deactivated => (
                "Tài khoản của bạn đã bị vô hiệu hóa",
                $"Tài khoản CampusJob của bạn đã bị vô hiệu hóa. Lý do: {reasonText}",
                "VÔ HIỆU HÓA"
            ),
            AccountStatus.Active => (
                "Tài khoản của bạn đã được mở khóa",
                $"Tài khoản CampusJob của bạn đã được mở khóa và có thể đăng nhập lại bình thường. Lý do: {reasonText}",
                "MỞ KHÓA TÀI KHOẢN"
            ),
            _ => (
                "Trạng thái tài khoản đã được cập nhật",
                $"Trạng thái tài khoản CampusJob của bạn vừa được cập nhật. Lý do: {reasonText}",
                "THÔNG BÁO TÀI KHOẢN"
            )
        };

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var notifier = scope.ServiceProvider.GetService<IRealtimeNotifier>();
            var emailSender = scope.ServiceProvider.GetService<IEmailSender>();

            var now = DateTime.UtcNow;
            var eventType = $"ACCOUNT_{newStatus.ToString().ToUpperInvariant()}";

            var notification = new Notification
            {
                UserId = userId,
                NotificationType = "ACCOUNT_STATUS",
                Title = title,
                Content = content,
                IsRead = false,
                CreatedAtUtc = now,
                SourceEventType = eventType,
                SourceEventKey = $"ACCOUNT_STATUS:{userId}:{newStatus}:{now.Ticks}"
            };

            await context.Notifications.AddAsync(notification, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            await SendRealtimeSafelyAsync(
                notifier,
                userId,
                notification,
                new { status = newStatus.ToString().ToUpperInvariant(), reason = reasonText },
                _logger,
                cancellationToken);

            if (emailSender is not null && !string.IsNullOrWhiteSpace(recipientEmail))
            {
                try
                {
                    var htmlBody = NotificationOutboxMessageFormatter.BuildHtmlEmail(
                        recipientName ?? "bạn",
                        title,
                        content,
                        badgeLabel);
                    await emailSender.SendEmailAsync(
                        recipientEmail.Trim(),
                        $"[CampusJob] {title}",
                        htmlBody,
                        cancellationToken);
                }
                catch (Exception emailEx)
                {
                    _logger.LogWarning(
                        emailEx,
                        "Không thể gửi email thông báo trạng thái tài khoản ({Status}) tới {Email}",
                        newStatus,
                        recipientEmail);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi gửi thông báo thay đổi trạng thái tài khoản tới User {UserId}", userId);
        }
    }

    public async Task NotifyManagersRecruiterVerificationSubmittedAsync(
        long requestId,
        string recruiterId,
        string displayName,
        RecruiterEmployerType employerType,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var notifier = scope.ServiceProvider.GetService<IRealtimeNotifier>();

            var managerIds = await context.Users
                .AsNoTracking()
                .Where(u => (u.Role.Name == "MANAGER" || u.Role.Name == "ADMIN") && u.AccountStatus == AccountStatus.Active)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);

            if (managerIds.Count == 0) return;

            var typeLabel = employerType switch
            {
                RecruiterEmployerType.Individual => "Cá nhân / Hộ gia đình",
                RecruiterEmployerType.HouseholdStore => "Cửa hàng / Hộ kinh doanh",
                RecruiterEmployerType.Enterprise => "Doanh nghiệp / Công ty",
                _ => "Nhà tuyển dụng"
            };
            var now = DateTime.UtcNow;
            var title = "Hồ sơ xác minh Nhà tuyển dụng mới";
            var content = $"Nhà tuyển dụng \"{CleanSnippet(displayName, 80)}\" ({typeLabel}) vừa gửi hồ sơ xác minh uy tín #{requestId}.";

            var notifications = managerIds.Select(uid => new Notification
            {
                UserId = uid,
                NotificationType = "RECRUITER_VERIFICATION",
                Title = title,
                Content = content,
                IsRead = false,
                CreatedAtUtc = now,
                SourceEventType = "RECRUITER_VERIFICATION_SUBMITTED",
                SourceEventKey = $"REC_VERIF:{requestId}:SUBMITTED:{uid}"
            }).ToList();

            var keys = notifications.Select(n => n.SourceEventKey).ToArray();
            var existing = await context.Notifications.AsNoTracking()
                .Where(n => keys.Contains(n.SourceEventKey))
                .Select(n => n.SourceEventKey)
                .ToArrayAsync(cancellationToken);
            notifications = notifications.Where(n => !existing.Contains(n.SourceEventKey)).ToList();
            if (notifications.Count == 0) return;

            await context.Notifications.AddRangeAsync(notifications, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            foreach (var n in notifications)
            {
                await SendRealtimeSafelyAsync(
                    notifier,
                    n.UserId,
                    n,
                    new { requestId, recruiterId, target = "recruiter_verification", status = "PENDING_REVIEW" },
                    _logger,
                    cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Không thể gửi thông báo hồ sơ xác minh NTD mới #{RequestId} tới Manager.", requestId);
        }
    }

    public async Task NotifyRecruiterVerificationReviewedAsync(
        string recruiterId,
        long requestId,
        RecruiterVerificationStatus status,
        RecruiterEmployerType employerType,
        string? reason,
        string? managerId = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(recruiterId)) return;

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var notifier = scope.ServiceProvider.GetService<IRealtimeNotifier>();

            var badgeLabel = CampusJob.Domain.Rules.RecruiterVerificationRules.GetBadgeLabel(true, employerType) ?? "Đã xác minh";
            var (title, content, statusCode) = status switch
            {
                RecruiterVerificationStatus.Verified => (
                    "Hồ sơ xác minh Nhà tuyển dụng đã được duyệt",
                    $"Chúc mừng! Hồ sơ #{requestId} của bạn đã được Manager phê duyệt. Tài khoản và tin tuyển dụng của bạn hiện hiển thị huy hiệu \"{badgeLabel}\".",
                    "VERIFIED"
                ),
                RecruiterVerificationStatus.ChangesRequested => (
                    "Hồ sơ xác minh cần bổ sung thông tin",
                    $"Hồ sơ xác minh #{requestId} cần chỉnh sửa/bổ sung: {(string.IsNullOrWhiteSpace(reason) ? "Vui lòng kiểm tra lại thông tin đã khai báo." : reason.Trim())}",
                    "CHANGES_REQUESTED"
                ),
                RecruiterVerificationStatus.Revoked => (
                    "Dấu xác minh Nhà tuyển dụng đã bị thu hồi",
                    $"Dấu xác minh từ hồ sơ #{requestId} đã bị thu hồi. Lý do: {(string.IsNullOrWhiteSpace(reason) ? "Thông tin không còn đáp ứng điều kiện xác thực." : reason.Trim())}",
                    "REVOKED"
                ),
                _ => (
                    "Hồ sơ xác minh Nhà tuyển dụng bị từ chối",
                    $"Hồ sơ xác minh #{requestId} chưa được phê duyệt. Lý do: {(string.IsNullOrWhiteSpace(reason) ? "Thông tin cung cấp chưa đủ điều kiện đối soát." : reason.Trim())}",
                    "REJECTED"
                )
            };

            var now = DateTime.UtcNow;
            var notification = new Notification
            {
                UserId = recruiterId,
                NotificationType = "RECRUITER_VERIFICATION",
                Title = title,
                Content = content,
                IsRead = false,
                CreatedAtUtc = now,
                SourceEventType = $"RECRUITER_VERIFICATION_{statusCode}",
                SourceEventKey = $"REC_VERIF:{requestId}:{statusCode}:{now.Ticks}"
            };

            await context.Notifications.AddAsync(notification, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            await SendRealtimeSafelyAsync(
                notifier,
                recruiterId,
                notification,
                new { requestId, status = statusCode, target = "recruiter_verification" },
                _logger,
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Không thể gửi thông báo kết quả xác minh NTD #{RequestId} tới {RecruiterId}.", requestId, recruiterId);
        }
    }
}
