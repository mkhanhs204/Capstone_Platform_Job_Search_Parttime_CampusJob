using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Logging;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Moderation;

public sealed record AiModerationFailureInfo(
    string ErrorCode,
    string ErrorSummaryVi,
    string? ProviderDetail,
    int? HttpStatusCode,
    Exception? RootException);

public static class AiModerationFailureDiagnostics
{
    public const string SystemLogEventType = "AI_MODERATION_FAILED";
    public const string FallbackActionCode = "ROUTED_TO_MANAGER_PENDING_QUEUE";

    private static readonly Regex SecretPattern = new(
        @"(?i)(bearer\s+)[a-z0-9._~+/=-]+|((?:api[_-]?key|x-goog-api-key|token|secret|password)\s*[=:]\s*)[^\s,;""']+",
        RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(100));

    public static AiModerationFailureInfo Describe(Exception exception)
    {
        var root = exception is AppException appEx && appEx.InnerException is not null
            ? appEx.InnerException
            : exception;

        if (root is HttpRequestException httpEx)
        {
            var statusCode = httpEx.StatusCode is { } code ? (int)code : (int?)null;
            var providerDetail = SanitizeDetail(httpEx.Message);
            if (statusCode.HasValue)
            {
                var summary = statusCode.Value switch
                {
                    400 => "Gemini AI từ chối yêu cầu (HTTP 400 — dữ liệu yêu cầu hoặc API Key không hợp lệ).",
                    401 => "Xác thực Gemini AI thất bại (HTTP 401 — API Key không hợp lệ hoặc đã hết hiệu lực).",
                    403 => "Không có quyền truy cập Gemini AI (HTTP 403 — API Key bị từ chối hoặc chưa bật quyền gọi model).",
                    404 => "Không tìm thấy model Gemini AI được cấu hình (HTTP 404).",
                    429 => "Gemini AI vượt giới hạn hạn mức / tốc độ gọi API (HTTP 429 — Quota / Rate Limit Exceeded).",
                    >= 500 and <= 599 => $"Máy chủ Gemini AI đang gặp sự cố hoặc quá tải (HTTP {statusCode.Value}).",
                    _ => $"Gemini AI trả về lỗi HTTP {statusCode.Value}."
                };

                return new AiModerationFailureInfo(
                    ErrorCode: $"HTTP_{statusCode.Value}",
                    ErrorSummaryVi: summary,
                    ProviderDetail: providerDetail,
                    HttpStatusCode: statusCode.Value,
                    RootException: root);
            }

            return new AiModerationFailureInfo(
                ErrorCode: "NETWORK_ERROR",
                ErrorSummaryVi: "Không thể kết nối mạng tới máy chủ Gemini AI.",
                ProviderDetail: providerDetail,
                HttpStatusCode: null,
                RootException: root);
        }

        if (root is OperationCanceledException or TimeoutException)
        {
            return new AiModerationFailureInfo(
                ErrorCode: "TIMEOUT",
                ErrorSummaryVi: "Kết nối Gemini AI bị quá thời gian chờ (timeout).",
                ProviderDetail: SanitizeDetail(root.Message),
                HttpStatusCode: null,
                RootException: root);
        }

        if (root is JsonException)
        {
            return new AiModerationFailureInfo(
                ErrorCode: "INVALID_JSON",
                ErrorSummaryVi: "Gemini AI trả về định dạng JSON không hợp lệ.",
                ProviderDetail: SanitizeDetail(root.Message),
                HttpStatusCode: null,
                RootException: root);
        }

        if (root is InvalidDataException)
        {
            return new AiModerationFailureInfo(
                ErrorCode: "INVALID_RESPONSE",
                ErrorSummaryVi: "Phản hồi từ Gemini AI không đúng cấu trúc kiểm duyệt yêu cầu.",
                ProviderDetail: SanitizeDetail(root.Message),
                HttpStatusCode: null,
                RootException: root);
        }

        if (root is InvalidOperationException)
        {
            var detail = SanitizeDetail(root.Message);
            var isKeyError = root.Message.Contains("ApiKey", StringComparison.OrdinalIgnoreCase)
                || root.Message.Contains("API Key", StringComparison.OrdinalIgnoreCase);

            return new AiModerationFailureInfo(
                ErrorCode: isKeyError ? "INVALID_API_KEY" : "CONFIG_ERROR",
                ErrorSummaryVi: isKeyError
                    ? "Cấu hình Gemini API Key bị thiếu hoặc không hợp lệ."
                    : "Lỗi cấu hình dịch vụ kiểm duyệt Gemini AI.",
                ProviderDetail: detail,
                HttpStatusCode: null,
                RootException: root);
        }

        return new AiModerationFailureInfo(
            ErrorCode: root.GetType().Name.ToUpperInvariant(),
            ErrorSummaryVi: "Dịch vụ kiểm duyệt Gemini AI tạm thời không khả dụng.",
            ProviderDetail: SanitizeDetail(root.Message),
            HttpStatusCode: null,
            RootException: root);
    }

    public static AiModerationFailureInfo FromFailedResult(AiModerationResult result)
    {
        var detail = SanitizeDetail(result.Summary);
        return new AiModerationFailureInfo(
            ErrorCode: result.Status == AiAnalysisStatus.Blocked ? "AI_BLOCKED" : "AI_ANALYSIS_FAILED",
            ErrorSummaryVi: result.Status == AiAnalysisStatus.Blocked
                ? "Bộ lọc an toàn của Gemini AI đã chặn phân tích nội dung."
                : "Gemini AI trả về trạng thái phân tích thất bại.",
            ProviderDetail: detail,
            HttpStatusCode: null,
            RootException: null);
    }

    public static string BuildManagerJobFallbackSummary(AiModerationFailureInfo failure)
        => $"Hệ thống kiểm duyệt AI (Gemini) tạm thời gặp sự cố ({failure.ErrorCode}) nên tin tuyển dụng được chuyển vào hàng chờ để Quản lý kiểm duyệt thủ công.";

    public static string BuildManagerPostFallbackSummary(AiModerationFailureInfo failure)
        => $"Hệ thống kiểm duyệt AI (Gemini) tạm thời gặp sự cố ({failure.ErrorCode}) nên bài viết được chuyển vào hàng chờ để Quản lý kiểm duyệt thủ công.";

    public static async Task LogAndNotifyAsync(
        ISystemAudit? audit,
        IModerationNotificationService? notifications,
        string contentType,
        long contentId,
        string? contentLabel,
        string operation,
        string? actorUserId,
        AiModerationFailureInfo failure,
        CancellationToken cancellationToken = default)
    {
        var normalizedType = string.Equals(contentType, "POST", StringComparison.OrdinalIgnoreCase)
            ? "POST"
            : "JOB";
        var targetNameVi = normalizedType == "POST" ? "bài viết cộng đồng" : "tin tuyển dụng";
        var cleanLabel = CleanSnippet(contentLabel, 120);

        if (audit is not null)
        {
            try
            {
                var detailSuffix = string.IsNullOrWhiteSpace(failure.ProviderDetail)
                    ? string.Empty
                    : $" Chi tiết kỹ thuật: {failure.ProviderDetail}";
                var message = $"Gemini AI kiểm duyệt {targetNameVi} #{contentId} thất bại ({failure.ErrorCode} — {failure.ErrorSummaryVi}) Nội dung đã được chuyển vào hàng chờ kiểm duyệt của Quản lý.{detailSuffix}";

                var metadata = (AuditLog.Current ?? new AuditMetadata()) with
                {
                    ActorId = string.IsNullOrWhiteSpace(actorUserId) ? AuditLog.Current?.ActorId : actorUserId,
                    Source = "GeminiModeration"
                };

                var log = AuditLog.Create(
                    eventType: SystemLogEventType,
                    message: message,
                    details: new
                    {
                        service = "Gemini",
                        contentType = normalizedType,
                        contentId,
                        contentLabel = cleanLabel,
                        operation,
                        errorCode = failure.ErrorCode,
                        errorSummary = failure.ErrorSummaryVi,
                        providerDetail = failure.ProviderDetail,
                        httpStatusCode = failure.HttpStatusCode,
                        fallbackAction = FallbackActionCode
                    },
                    category: SystemLogCategory.System,
                    level: SystemLogLevel.Error,
                    exception: failure.RootException,
                    metadata: metadata);
                log.StatusCode = failure.HttpStatusCode;

                await audit.WriteAsync(log, CancellationToken.None);
            }
            catch
            {
                // Best-effort system audit logging; never fail the user's saved submission.
            }
        }

        if (notifications is not null)
        {
            try
            {
                await notifications.NotifyAdminsGeminiFailureAsync(
                    normalizedType,
                    contentId,
                    cleanLabel,
                    operation,
                    failure.ErrorCode,
                    failure.ErrorSummaryVi,
                    failure.ProviderDetail,
                    cancellationToken);
            }
            catch
            {
                // Best-effort admin alert; never fail the user's saved submission.
            }
        }
    }

    public static string? SanitizeDetail(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var trimmed = Regex.Replace(raw.Trim(), @"\s+", " ");
        try
        {
            trimmed = SecretPattern.Replace(trimmed, match =>
                match.Groups[1].Success
                    ? match.Groups[1].Value + "[REDACTED]"
                    : match.Groups[2].Value + "[REDACTED]");
        }
        catch (RegexMatchTimeoutException)
        {
            return "[REDACTED]";
        }

        return trimmed.Length > 500 ? trimmed[..500] : trimmed;
    }

    private static string CleanSnippet(string? input, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var text = Regex.Replace(input, "<.*?>", " ");
        text = WebUtility.HtmlDecode(text);
        text = Regex.Replace(text, @"\s+", " ").Trim();
        return text.Length > maxLength ? text[..(maxLength - 3)] + "..." : text;
    }
}
