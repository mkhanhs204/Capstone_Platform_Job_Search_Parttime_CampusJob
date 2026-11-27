using System.Threading;
using System.Threading.Tasks;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Abstractions.Persistence;

public sealed record JobModerationNotificationDetails(
    bool QuotaRefunded = false,
    string? RefundedQuotaType = null,
    int? WarningCount = null,
    int MaxWarnings = 5,
    bool AccountLocked = false
);

/// <summary>
/// Dịch vụ thông báo quy trình kiểm duyệt nội dung:
/// 1. Thông báo cho Quản lý (Manager/Admin) khi có nội dung mới cần kiểm duyệt.
/// 2. Thông báo cho Người đăng khi bài viết/tin tuyển dụng mới đang chờ kiểm duyệt.
/// 3. Thông báo cho Người đăng và Quản lý khi nội dung đã được kiểm duyệt xong (Phê duyệt hoặc Từ chối/Ẩn).
/// </summary>
public interface IModerationNotificationService
{
    /// <summary>
    /// Gửi thông báo đến toàn bộ Quản lý / Admin khi có tin tuyển dụng mới cần kiểm duyệt.
    /// </summary>
    Task NotifyManagersPendingJobAsync(long jobId, string jobTitle, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gửi thông báo đến toàn bộ Quản lý / Admin khi có bài viết cộng đồng mới cần kiểm duyệt.
    /// </summary>
    Task NotifyManagersPendingPostAsync(long postId, string contentSnippet, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gửi cảnh báo System Log tới toàn bộ Admin khi Gemini AI gặp lỗi trong quá trình kiểm duyệt
    /// và nội dung đã được chuyển sang hàng chờ kiểm duyệt thủ công của Quản lý.
    /// </summary>
    Task NotifyAdminsGeminiFailureAsync(
        string contentType,
        long contentId,
        string contentLabel,
        string operation,
        string errorCode,
        string errorSummary,
        string? providerDetail,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    /// <summary>
    /// Gửi thông báo đến Quản lý / Admin khi bài viết cộng đồng đang chờ duyệt / vi phạm được tác giả sửa lại và AI đánh giá lại.
    /// </summary>
    Task NotifyManagersPostUpdatedByAuthorAsync(
        long postId,
        string contentSnippet,
        PostModerationStatus aiDecisionStatus,
        PostModerationStatus effectiveStatus,
        bool isHidden,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    /// <summary>
    /// Gửi thông báo đến Quản lý / Admin khi tin tuyển dụng đang bị vi phạm / chờ xử lý được NTD cập nhật lại và được AI đánh giá lại.
    /// </summary>
    Task NotifyManagersJobUpdatedByRecruiterAsync(
        long jobId,
        string jobTitle,
        JobAiModerationStatus aiStatus,
        JobManagerModerationStatus managerStatus,
        JobManagerModerationStatus previousModerationStatus,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    /// <summary>
    /// Gửi thông báo đến Tác giả bài viết khi bài viết mới tạo cần qua hàng đợi kiểm duyệt.
    /// </summary>
    Task NotifyAuthorPostPendingReviewAsync(string authorId, long postId, string contentSnippet, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gửi thông báo đến Nhà tuyển dụng khi tin mới tạo cần qua hàng đợi kiểm duyệt.
    /// </summary>
    Task NotifyRecruiterJobPendingReviewAsync(string recruiterId, long jobId, string jobTitle, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gửi thông báo đến Nhà tuyển dụng (và Quản lý duyệt) khi tin tuyển dụng đã được kiểm duyệt xong.
    /// </summary>
    Task NotifyRecruiterJobModeratedAsync(string recruiterId, long jobId, string jobTitle, string decision, string? note, string? managerId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gửi thông báo kiểm duyệt tin tuyển dụng kèm thông tin hoàn quota, số lần cảnh cáo và trạng thái khóa tài khoản (nếu có).
    /// </summary>
    Task NotifyRecruiterJobModeratedAsync(
        string recruiterId,
        long jobId,
        string jobTitle,
        string decision,
        string? note,
        JobModerationNotificationDetails? details,
        string? managerId = null,
        CancellationToken cancellationToken = default)
        => NotifyRecruiterJobModeratedAsync(recruiterId, jobId, jobTitle, decision, note, managerId, cancellationToken);

    /// <summary>
    /// Gửi thông báo đến Tác giả bài viết (và Quản lý duyệt) khi bài viết cộng đồng đã được kiểm duyệt xong (Phê duyệt hoặc Từ chối/Ẩn).
    /// </summary>
    Task NotifyAuthorPostModeratedAsync(string authorId, long postId, string contentSnippet, bool isHidden, string? reason, string? managerId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gửi thông báo trong hệ thống và email kèm lý do đến người dùng khi trạng thái tài khoản thay đổi (ví dụ bị khóa hoặc mở khóa).
    /// </summary>
    Task NotifyUserAccountStatusChangedAsync(
        string userId,
        string? recipientEmail,
        string? recipientName,
        AccountStatus newStatus,
        string reason,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    Task NotifyManagersRecruiterVerificationSubmittedAsync(
        long requestId,
        string recruiterId,
        string displayName,
        RecruiterEmployerType employerType,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    Task NotifyRecruiterVerificationReviewedAsync(
        string recruiterId,
        long requestId,
        RecruiterVerificationStatus status,
        RecruiterEmployerType employerType,
        string? reason,
        string? managerId = null,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
