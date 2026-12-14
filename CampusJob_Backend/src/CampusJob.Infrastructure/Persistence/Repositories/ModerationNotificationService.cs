using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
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

    internal static async Task SendRealtimeSafelyAsync(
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

            var jobInfo = await context.Jobs
                .AsNoTracking()
                .Where(j => j.Id == jobId)
                .Select(j => new { j.Version, j.RecruiterId, j.AiModerationResultJson })
                .SingleOrDefaultAsync(cancellationToken);
            if (jobInfo is null) return;
            var aiFailedFallback = !string.IsNullOrWhiteSpace(jobInfo.AiModerationResultJson)
                && (jobInfo.AiModerationResultJson.Contains("\"Status\":\"Failed\"", StringComparison.OrdinalIgnoreCase)
                    || jobInfo.AiModerationResultJson.Contains("\"Status\":2", StringComparison.OrdinalIgnoreCase)
                    || jobInfo.AiModerationResultJson.Contains("tạm thời gặp sự cố", StringComparison.OrdinalIgnoreCase)
                    || jobInfo.AiModerationResultJson.Contains("tạm thời gián đoạn", StringComparison.OrdinalIgnoreCase));

            var managerIds = await context.Users
                .AsNoTracking()
                .Where(u => u.Role.Name == "MANAGER"
                    && u.AccountStatus == AccountStatus.Active
                    && u.Id != jobInfo.RecruiterId)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);

            if (managerIds.Count == 0) return;

            var now = DateTime.UtcNow;
            var cleanTitle = (jobTitle ?? "").Trim();
            var title = aiFailedFallback
                ? "Tin tuyển dụng cần Quản lý duyệt (AI gặp sự cố)"
                : "Tin tuyển dụng mới cần kiểm duyệt";
            var content = aiFailedFallback
                ? $"Hệ thống AI (Gemini) tạm thời gặp sự cố khi quét tin \"{cleanTitle}\". Tin đã được chuyển vào hàng chờ để Quản lý kiểm duyệt thủ công."
                : $"Nhà tuyển dụng vừa gửi tin \"{cleanTitle}\". Vui lòng kiểm tra và phê duyệt nội dung.";

            var payload = new { jobId, target = "job", status = "PENDING", targetUrl = $"/manager/jobs?jobId={jobId}" };
            var payloadJson = JsonSerializer.Serialize(payload);
            var notifications = managerIds.Select(uid => new Notification
            {
                UserId = uid,
                NotificationType = "JOB_MODERATION",
                Payload = payloadJson,
                Title = title,
                Content = content,
                IsRead = false,
                CreatedAtUtc = now,
                SourceEventType = "JOB_PENDING",
                SourceEventKey = $"JOB_MOD:{jobId}:PENDING:{uid}:{jobInfo.Version:N}"
            }).ToList();

            var keys = notifications.Select(n => n.SourceEventKey).ToArray();
            var existing = await context.Notifications.AsNoTracking().Where(n => keys.Contains(n.SourceEventKey)).Select(n => n.SourceEventKey).ToArrayAsync(cancellationToken);
            notifications = notifications.Where(n => !existing.Contains(n.SourceEventKey)).ToList();
            if (notifications.Count == 0) return;
            await context.Notifications.AddRangeAsync(notifications, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            foreach (var n in notifications)
            {
                await SendRealtimeSafelyAsync(notifier, n.UserId, n, payload, _logger, cancellationToken);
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

            var jobInfo = await context.Jobs
                .AsNoTracking()
                .Where(j => j.Id == jobId)
                .Select(j => new { j.Version, j.RecruiterId })
                .SingleOrDefaultAsync(cancellationToken);
            if (jobInfo is null) return;

            var managerIds = await context.Users
                .AsNoTracking()
                .Where(u => u.Role.Name == "MANAGER"
                    && u.AccountStatus == AccountStatus.Active
                    && u.Id != jobInfo.RecruiterId)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);

            if (managerIds.Count == 0) return;

            var now = DateTime.UtcNow;
            var cleanTitle = (jobTitle ?? "").Trim();

            string title;
            string content;
            string statusStr;

            if (previousModerationStatus == JobManagerModerationStatus.ChangesRequested
                && managerStatus == JobManagerModerationStatus.Pending)
            {
                title = "Tin yêu cầu chỉnh sửa đã được NTD gửi duyệt lại";
                content = $"Nhà tuyển dụng đã chỉnh sửa và gửi lại tin #{jobId} (\"{cleanTitle}\") theo yêu cầu. Tin được chuyển thẳng về hàng chờ để Quản lý tự kiểm duyệt.";
                statusStr = "PENDING";
            }
            else if (managerStatus == JobManagerModerationStatus.NotRequired && aiStatus == JobAiModerationStatus.Approved)
            {
                title = "Tin tuyển dụng vi phạm đã được NTD sửa sạch (AI tự động duyệt)";
                content = $"Nhà tuyển dụng đã cập nhật lại tin #{jobId} (\"{cleanTitle}\"). AI đã quét lại và phê duyệt an toàn (không còn vi phạm). Tin đã được tự động mở công khai.";
                statusStr = "AUTO_APPROVED";
            }
            else if (aiStatus == JobAiModerationStatus.Rejected || managerStatus == JobManagerModerationStatus.Rejected)
            {
                title = "Tin tuyển dụng cập nhật lại bị AI từ chối chặn trực tiếp";
                content = $"Nhà tuyển dụng đã cập nhật lại tin #{jobId} (\"{cleanTitle}\"), tuy nhiên AI đã chặn trực tiếp do vi phạm nghiêm trọng.";
                statusStr = "REJECTED";
            }
            else // Pending / Flagged
            {
                title = "Tin tuyển dụng sửa lại cần Quản lý duyệt lại";
                content = $"Nhà tuyển dụng đã cập nhật lại tin #{jobId} (\"{cleanTitle}\"). Tin đang ở hàng chờ để Quản lý kiểm duyệt lại.";
                statusStr = "PENDING";
            }

            var payload = new { jobId, target = "job", status = statusStr, aiStatus = aiStatus.ToString(), managerStatus = managerStatus.ToString(), targetUrl = $"/manager/jobs?jobId={jobId}" };
            var payloadJson = JsonSerializer.Serialize(payload);
            var notifications = managerIds.Select(uid => new Notification
            {
                UserId = uid,
                NotificationType = "JOB_MODERATION",
                Payload = payloadJson,
                Title = title,
                Content = content,
                IsRead = false,
                CreatedAtUtc = now,
                SourceEventType = "JOB_UPDATED_MODERATION",
                SourceEventKey = $"JOB_MOD:{jobId}:UPDATED:{uid}:{jobInfo.Version:N}"
            }).ToList();

            var keys = notifications.Select(n => n.SourceEventKey).ToArray();
            var existing = await context.Notifications.AsNoTracking().Where(n => keys.Contains(n.SourceEventKey)).Select(n => n.SourceEventKey).ToArrayAsync(cancellationToken);
            notifications = notifications.Where(n => !existing.Contains(n.SourceEventKey)).ToList();
            if (notifications.Count == 0) return;
            await context.Notifications.AddRangeAsync(notifications, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            foreach (var n in notifications)
            {
                await SendRealtimeSafelyAsync(notifier, n.UserId, n, payload, _logger, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi gửi thông báo tin tuyển dụng cập nhật lại #{JobId} tới Managers", jobId);
        }
    }

    public Task NotifyRecruiterJobPendingReviewAsync(string recruiterId, long jobId, string jobTitle, CancellationToken cancellationToken = default)
    {
        // Không gửi thông báo ngược lại cho chính Nhà tuyển dụng vừa đăng/sửa tin (UI đã hiển thị trạng thái chờ duyệt).
        return Task.CompletedTask;
    }

    public async Task NotifyManagersPendingPostAsync(long postId, string contentSnippet, CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var notifier = scope.ServiceProvider.GetService<IRealtimeNotifier>();

            var postInfo = await context.Posts
                .AsNoTracking()
                .Where(p => p.Id == postId)
                .Select(p => new { p.UserId, p.AiModerationResultJson })
                .SingleOrDefaultAsync(cancellationToken);
            var authorId = postInfo?.UserId;
            var aiFailedFallback = !string.IsNullOrWhiteSpace(postInfo?.AiModerationResultJson)
                && (postInfo.AiModerationResultJson.Contains("\"Status\":\"Failed\"", StringComparison.OrdinalIgnoreCase)
                    || postInfo.AiModerationResultJson.Contains("\"Status\":2", StringComparison.OrdinalIgnoreCase)
                    || postInfo.AiModerationResultJson.Contains("tạm thời gặp sự cố", StringComparison.OrdinalIgnoreCase));

            var managerIds = await context.Users
                .AsNoTracking()
                .Where(u => u.Role.Name == "MANAGER"
                    && u.AccountStatus == AccountStatus.Active
                    && (authorId == null || u.Id != authorId))
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);

            if (managerIds.Count == 0) return;

            var now = DateTime.UtcNow;
            var snippet = CleanSnippet(contentSnippet);
            var title = aiFailedFallback
                ? "Bài viết cộng đồng cần Quản lý duyệt (AI gặp sự cố)"
                : "Bài viết cộng đồng mới cần kiểm duyệt";
            var content = aiFailedFallback
                ? (string.IsNullOrWhiteSpace(snippet)
                    ? "Hệ thống AI (Gemini) tạm thời gặp sự cố khi quét bài viết cộng đồng mới. Bài viết đã được chuyển vào hàng chờ để Quản lý duyệt thủ công."
                    : $"Hệ thống AI (Gemini) tạm thời gặp sự cố khi quét bài viết \"{snippet}\". Bài viết đã được chuyển vào hàng chờ để Quản lý duyệt thủ công.")
                : (string.IsNullOrWhiteSpace(snippet)
                    ? "Có bài viết cộng đồng mới trong hàng đợi chờ Quản lý kiểm duyệt."
                    : $"Có bài viết mới trong hàng chờ duyệt: \"{snippet}\".");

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

    public async Task NotifyAdminsGeminiFailureAsync(
        string contentType,
        long contentId,
        string contentLabel,
        string operation,
        string errorCode,
        string errorSummary,
        string? providerDetail,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var notifier = scope.ServiceProvider.GetService<IRealtimeNotifier>();

            var adminIds = await context.Users
                .AsNoTracking()
                .Where(u => u.Role.Name == "ADMIN" && u.AccountStatus == AccountStatus.Active)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);

            if (adminIds.Count == 0) return;

            var now = DateTime.UtcNow;
            var isPost = string.Equals(contentType, "POST", StringComparison.OrdinalIgnoreCase);
            var targetText = isPost ? "bài viết cộng đồng" : "tin tuyển dụng";
            var snippet = CleanSnippet(contentLabel);
            var snippetPart = string.IsNullOrWhiteSpace(snippet) ? string.Empty : $" (\"{snippet}\")";
            var safeErrorCode = string.IsNullOrWhiteSpace(errorCode) ? "UNKNOWN" : errorCode.Trim();
            var detailSuffix = string.IsNullOrWhiteSpace(providerDetail)
                ? string.Empty
                : $" Chi tiết: {CleanSnippet(providerDetail, 180)}.";

            var title = $"Cảnh báo System Log: Gemini AI lỗi ({safeErrorCode})";
            var content = $"Gemini AI gặp lỗi khi kiểm duyệt {targetText} #{contentId}{snippetPart}: {errorSummary}{detailSuffix} Nội dung đã được chuyển vào hàng chờ kiểm duyệt của Quản lý. Vui lòng kiểm tra Nhật ký hệ thống.";
            var payloadObject = new
            {
                targetUrl = "/admin/logs?eventType=AI_MODERATION_FAILED&level=2",
                eventType = "AI_MODERATION_FAILED",
                service = "Gemini",
                contentType = isPost ? "POST" : "JOB",
                contentId,
                operation,
                errorCode = safeErrorCode,
                errorSummary
            };
            var payloadJson = JsonSerializer.Serialize(payloadObject);

            var notifications = adminIds.Select(uid => new Notification
            {
                UserId = uid,
                NotificationType = "SYSTEM",
                Title = title,
                Content = content,
                Payload = payloadJson,
                IsRead = false,
                CreatedAtUtc = now,
                SourceEventType = "AI_MODERATION_FAILED",
                SourceEventKey = $"AI_MOD_FAIL:{(isPost ? "POST" : "JOB")}:{contentId}:{uid}:{now.Ticks}"
            }).ToList();

            await context.Notifications.AddRangeAsync(notifications, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            foreach (var n in notifications)
            {
                await SendRealtimeSafelyAsync(notifier, n.UserId, n, payloadObject, _logger, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi gửi thông báo cảnh báo Gemini AI lỗi cho {ContentType} #{ContentId} tới Admins", contentType, contentId);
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

            var postInfo = await context.Posts
                .AsNoTracking()
                .Where(p => p.Id == postId)
                .Select(p => new { p.UserId, p.AiModerationResultJson })
                .SingleOrDefaultAsync(cancellationToken);
            var authorId = postInfo?.UserId;
            var aiFailedFallback = !string.IsNullOrWhiteSpace(postInfo?.AiModerationResultJson)
                && (postInfo.AiModerationResultJson.Contains("\"Status\":\"Failed\"", StringComparison.OrdinalIgnoreCase)
                    || postInfo.AiModerationResultJson.Contains("\"Status\":2", StringComparison.OrdinalIgnoreCase)
                    || postInfo.AiModerationResultJson.Contains("tạm thời gặp sự cố", StringComparison.OrdinalIgnoreCase));

            var managerIds = await context.Users
                .AsNoTracking()
                .Where(u => u.Role.Name == "MANAGER"
                    && u.AccountStatus == AccountStatus.Active
                    && (authorId == null || u.Id != authorId))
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
            else if (aiFailedFallback)
            {
                title = "Bài viết sửa lại cần Quản lý kiểm duyệt thủ công";
                content = $"Tác giả vừa chỉnh sửa bài viết #{postId}{snippetPart}. Hệ thống kiểm duyệt AI (Gemini) tạm thời gặp sự cố nên bài viết được chuyển vào hàng chờ để Quản lý duyệt thủ công.";
                statusStr = "PENDING";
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

    public Task NotifyAuthorPostPendingReviewAsync(string authorId, long postId, string contentSnippet, CancellationToken cancellationToken = default)
    {
        // Không gửi thông báo ngược lại cho chính tác giả vừa đăng/sửa bài viết (UI đã hiển thị trạng thái chờ duyệt).
        return Task.CompletedTask;
    }

    public Task NotifyRecruiterJobModeratedAsync(
        string recruiterId,
        long jobId,
        string jobTitle,
        string decision,
        string? note,
        string? managerId = null,
        CancellationToken cancellationToken = default)
        => NotifyRecruiterJobModeratedAsync(recruiterId, jobId, jobTitle, decision, note, details: null, managerId, cancellationToken);

    public async Task NotifyRecruiterJobModeratedAsync(
        string recruiterId,
        long jobId,
        string jobTitle,
        string decision,
        string? note,
        JobModerationNotificationDetails? details,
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
            var quotaLabel = string.Equals(details?.RefundedQuotaType, "URGENT", StringComparison.OrdinalIgnoreCase)
                ? "tin tuyển gấp"
                : "tin thường";

            if (dec == "APPROVED" || dec == "APPROVE")
            {
                title = "Tin tuyển dụng đã được phê duyệt";
                content = $"Tin tuyển dụng \"{jobTitle}\" của bạn đã được kiểm duyệt thành công và đang hiển thị công khai trên CampusJob.";
            }
            else if (dec == "REJECTED" || dec == "REJECT")
            {
                if (details?.WarningCount is int warningCount)
                {
                    var maxWarnings = details.MaxWarnings > 0 ? details.MaxWarnings : 5;
                    title = details.AccountLocked
                        ? $"Tin bị từ chối & Tài khoản bị khóa ({warningCount}/{maxWarnings} lần cảnh cáo)"
                        : $"Tin tuyển dụng bị từ chối & Cảnh cáo lần {warningCount}/{maxWarnings}";

                    var parts = new List<string>
                    {
                        $"Tin tuyển dụng \"{jobTitle}\" của bạn đã bị Quản lý từ chối thẳng. Lý do: {reasonText}"
                    };

                    if (details.QuotaRefunded)
                    {
                        parts.Add($"Hệ thống đã hoàn lại +1 lượt đăng tin ({quotaLabel}) vào số dư của bạn.");
                    }

                    if (details.AccountLocked)
                    {
                        parts.Add($"Tài khoản của bạn đã ghi nhận đủ {warningCount}/{maxWarnings} lần cảnh cáo vi phạm nên đã bị hệ thống tự động khóa.");
                    }
                    else
                    {
                        var remaining = Math.Max(0, maxWarnings - warningCount);
                        parts.Add($"Đây là cảnh cáo lần {warningCount}/{maxWarnings}. Sau mỗi 3 ngày không có cảnh cáo mới, số lần cảnh cáo giảm 1. Tài khoản sẽ bị khóa nếu nhận thêm {remaining} cảnh cáo trước khi được giảm.");
                    }

                    content = string.Join(" ", parts);
                }
                else
                {
                    title = "Tin tuyển dụng bị từ chối kiểm duyệt";
                    content = $"Tin tuyển dụng \"{jobTitle}\" của bạn đã bị từ chối kiểm duyệt. Lý do: {reasonText}";
                    if (details?.QuotaRefunded == true)
                        content += $" Hệ thống đã hoàn lại 1 lượt đăng {quotaLabel}.";
                }
            }
            else if (dec == "CHANGES_REQUESTED" || dec == "CHANGES")
            {
                title = "Yêu cầu chỉnh sửa tin tuyển dụng";
                content = $"Tin tuyển dụng \"{jobTitle}\" của bạn cần được chỉnh sửa trước khi phê duyệt. Lượt đăng tin (quota) của bạn vẫn được giữ nguyên (không bị trừ thêm khi sửa tin). Ghi chú từ Quản lý: {reasonText}";
            }
            else
            {
                return;
            }

            var now = DateTime.UtcNow;

            // 1. Gửi thông báo đến Nhà tuyển dụng (Người đăng) — không tự gửi nếu trùng manager thao tác
            if (!string.IsNullOrWhiteSpace(recruiterId)
                && !string.Equals(recruiterId, managerId, StringComparison.OrdinalIgnoreCase))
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
                await SendRealtimeSafelyAsync(
                    notifier,
                    recruiterId,
                    recruiterNotification,
                    new
                    {
                        jobId,
                        target = "job",
                        decision = dec,
                        status = dec,
                        quotaRefunded = details?.QuotaRefunded ?? false,
                        refundedQuotaType = details?.RefundedQuotaType,
                        warningCount = details?.WarningCount,
                        maxWarnings = details?.MaxWarnings ?? 5,
                        accountLocked = details?.AccountLocked ?? false
                    },
                    _logger,
                    cancellationToken);
            }

            // 2. Manager là người trực tiếp thao tác nên KHÔNG tạo/gửi thông báo ngược lại cho chính Manager;
            // chỉ đánh dấu đã đọc các thông báo chờ duyệt trước đó của tin này.
            if (!string.IsNullOrWhiteSpace(managerId))
            {
                var pendingNotifs = await context.Notifications
                    .Where(n => n.UserId == managerId && !n.IsRead && n.SourceEventType == "JOB_PENDING" && n.SourceEventKey != null && n.SourceEventKey.StartsWith($"JOB_MOD:{jobId}:PENDING:"))
                    .ToListAsync(cancellationToken);
                if (pendingNotifs.Count > 0)
                {
                    foreach (var pn in pendingNotifs)
                    {
                        pn.IsRead = true;
                    }
                    await context.SaveChangesAsync(cancellationToken);
                }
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

            // 1. Gửi thông báo đến Tác giả bài viết (Người đăng) — không tự gửi nếu trùng manager thao tác
            if (!string.IsNullOrWhiteSpace(authorId)
                && !string.Equals(authorId, managerId, StringComparison.OrdinalIgnoreCase))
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

            // 2. Manager là người trực tiếp thao tác nên KHÔNG tạo/gửi thông báo ngược lại cho chính Manager;
            // chỉ đánh dấu đã đọc các thông báo chờ duyệt trước đó của bài viết này.
            if (!string.IsNullOrWhiteSpace(managerId))
            {
                var pendingNotifs = await context.Notifications
                    .Where(n => n.UserId == managerId && !n.IsRead && n.SourceEventType == "POST_PENDING" && n.SourceEventKey != null && n.SourceEventKey.StartsWith($"POST_MOD:{postId}:PENDING:"))
                    .ToListAsync(cancellationToken);
                if (pendingNotifs.Count > 0)
                {
                    foreach (var pn in pendingNotifs)
                    {
                        pn.IsRead = true;
                    }
                    await context.SaveChangesAsync(cancellationToken);
                }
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
                .Where(u => u.Role.Name == "MANAGER"
                    && u.AccountStatus == AccountStatus.Active
                    && u.Id != recruiterId)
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

            if (!string.Equals(recruiterId, managerId, StringComparison.OrdinalIgnoreCase))
            {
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

            if (!string.IsNullOrWhiteSpace(managerId))
            {
                var submittedKey = $"REC_VERIF:{requestId}:SUBMITTED:{managerId}";
                var pendingNotifs = await context.Notifications
                    .Where(n => n.UserId == managerId && !n.IsRead && n.SourceEventKey == submittedKey)
                    .ToListAsync(cancellationToken);
                if (pendingNotifs.Count > 0)
                {
                    foreach (var pn in pendingNotifs)
                    {
                        pn.IsRead = true;
                    }
                    await context.SaveChangesAsync(cancellationToken);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Không thể gửi thông báo kết quả xác minh NTD #{RequestId} tới {RecruiterId}.", requestId, recruiterId);
        }
    }
}
