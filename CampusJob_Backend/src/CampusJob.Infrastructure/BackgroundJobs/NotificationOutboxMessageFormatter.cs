using System.Text.Json;
using CampusJob.Domain.Entities;

namespace CampusJob.Infrastructure.BackgroundJobs;

public sealed record FormattedOutboxNotification(
    string Title,
    string Message,
    string EmailSubject,
    string EmailHtmlBody,
    object RealtimePayload
);

public static class NotificationOutboxMessageFormatter
{
    public static FormattedOutboxNotification Format(
        NotificationOutbox outbox,
        Notification? matchedInAppNotification = null)
    {
        var recipientName = outbox.RecipientUser?.FullName
            ?? outbox.RecipientUser?.Username
            ?? "bạn";

        var jobTitle = outbox.Application?.Job?.Title;
        var payloadElements = ParsePayloadDictionary(outbox.Payload);

        if (string.IsNullOrWhiteSpace(jobTitle) &&
            payloadElements.TryGetValue("jobTitle", out var payloadJobTitle) &&
            !string.IsNullOrWhiteSpace(payloadJobTitle))
        {
            jobTitle = payloadJobTitle;
        }

        var jobLabel = string.IsNullOrWhiteSpace(jobTitle)
            ? (payloadElements.TryGetValue("jobId", out var jid) ? $"công việc #{jid}" : "công việc")
            : $"\"{jobTitle}\"";

        var (defaultTitle, defaultMessage) = ResolveTitleAndMessage(
            outbox.EventType,
            jobLabel,
            payloadElements);

        var finalTitle = !string.IsNullOrWhiteSpace(matchedInAppNotification?.Title)
            ? matchedInAppNotification.Title
            : defaultTitle;

        var finalMessage = !string.IsNullOrWhiteSpace(matchedInAppNotification?.Content)
            ? matchedInAppNotification.Content
            : defaultMessage;

        var emailSubject = $"[CampusJob] {finalTitle}";
        var emailHtmlBody = BuildHtmlEmail(recipientName, finalTitle, finalMessage, outbox.EventType);

        var realtimePayload = new
        {
            outboxId = outbox.Id,
            eventKey = outbox.EventKey,
            eventType = outbox.EventType,
            applicationId = outbox.ApplicationId,
            data = payloadElements
        };

        return new FormattedOutboxNotification(
            finalTitle,
            finalMessage,
            emailSubject,
            emailHtmlBody,
            realtimePayload);
    }

    private static (string Title, string Message) ResolveTitleAndMessage(
        string eventType,
        string jobLabel,
        IReadOnlyDictionary<string, string> payload)
    {
        var normalizedType = (eventType ?? string.Empty).Trim().ToUpperInvariant();

        return normalizedType switch
        {
            "APPLICATION_OFFERED" => (
                "Bạn nhận được lời mời làm việc mới!",
                $"Nhà tuyển dụng vừa gửi lời mời nhận ca cho {jobLabel}. Vui lòng phản hồi xác nhận hoặc từ chối trước thời hạn."
            ),
            "OFFER_CONFIRMED" => (
                "Cập nhật xác nhận ca làm việc",
                $"Lời mời làm việc cho {jobLabel} đã được xác nhận thành công."
            ),
            "OFFER_DECLINED" => (
                "Cập nhật từ chối lời mời làm việc",
                $"Lời mời làm việc cho {jobLabel} đã bị từ chối."
            ),
            "AUTO_WITHDRAWN_CONFLICT" or "AUTO_CANCELLED_CONFLICT" => (
                "Tự động hủy đơn ứng tuyển trùng ca",
                $"Đơn ứng tuyển của {jobLabel} đã tự động được rút/hủy do trùng thời gian với một ca làm việc khác đã được xác nhận."
            ),
            "OFFER_REMINDER" => (
                "Sắp hết hạn trả lời lời mời",
                $"Lời mời làm việc cho {jobLabel} sắp hết hạn. Vui lòng xác nhận hoặc từ chối."
            ),
            "PAIR_PRIMARY_ENDED" => (
                "Ca 1 trong cặp không thành",
                $"Ca 1 trong cặp ca của bạn không thành. Vui lòng xem lại ca 2 ở {jobLabel}."
            ),
            "PAIR_SECONDARY_ENDED" => (
                "Ca 2 trong cặp không thành",
                $"Ca 2 ở {jobLabel} không thành. Ca 1 không thay đổi."
            ),
            "PAIR_SCHEDULE_CONFLICT" => (
                "Lịch của bạn trùng với ca làm",
                $"Lịch của bạn trùng với ca làm ở {jobLabel}. Hệ thống không tự hủy ca nào."
            ),
            "APPLICATION_OFFER_EXPIRED" => (
                "Lời mời làm việc đã hết hạn",
                $"Thời hạn phản hồi lời mời làm việc cho {jobLabel} đã kết thúc. Suất làm việc tạm giữ đã được giải phóng."
            ),
            "APPLICATION_COMPLETED" => (
                "Xác nhận hoàn thành ca làm việc",
                $"Ca làm việc của {jobLabel} đã được ghi nhận hoàn thành."
            ),
            "POST_JOB_REVIEW_REMINDER" => (
                "Nhắc nhở đánh giá ứng viên sau ca làm",
                $"Ứng viên của {jobLabel} đã hoàn thành ca làm việc. Hãy dành ít giây chấm sao và nhận xét ứng viên nhé!"
            ),
            "APPLICATION_REJECTED" => (
                "Cập nhật kết quả ứng tuyển",
                $"Rất tiếc, hồ sơ ứng tuyển của bạn cho {jobLabel} chưa phù hợp trong đợt tuyển này."
            ),
            "APPLICATION_NO_SHOW" => payload.TryGetValue("jobType", out var noShowJobType) &&
                string.Equals(noShowJobType, "ProjectDeadline", StringComparison.OrdinalIgnoreCase)
                ? (
                    "Ghi nhận không bàn giao dự án",
                    $"Nhà tuyển dụng đã ghi nhận bạn chưa bàn giao sản phẩm đúng hạn cho {jobLabel}."
                )
                : (
                    "Ghi nhận vắng mặt ca làm việc (No-Show)",
                    $"Nhà tuyển dụng đã ghi nhận trạng thái vắng mặt đối với ca làm việc của {jobLabel}."
                ),
            "APPLICATION_WITHDRAWN" => (
                "Ứng viên đã rút đơn ứng tuyển",
                $"Một ứng viên vừa rút đơn ứng tuyển khỏi {jobLabel}."
            ),
            "CANDIDATE_REVIEW_RECEIVED" => (
                "Bạn nhận được đánh giá mới từ Nhà tuyển dụng!",
                payload.TryGetValue("rating", out var rating)
                    ? $"Nhà tuyển dụng đã đánh giá {rating}/5 sao cho ca làm việc của {jobLabel}."
                    : $"Nhà tuyển dụng vừa gửi đánh giá cho ca làm việc của {jobLabel}."
            ),
            _ => (
                "Thông báo mới từ CampusJob",
                $"Bạn có một cập nhật mới liên quan đến {jobLabel}."
            )
        };
    }

    private static IReadOnlyDictionary<string, string> ParsePayloadDictionary(string rawPayload)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(rawPayload))
        {
            return result;
        }

        try
        {
            using var doc = JsonDocument.Parse(rawPayload);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    result[prop.Name] = prop.Value.ValueKind switch
                    {
                        JsonValueKind.String => prop.Value.GetString() ?? string.Empty,
                        JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
                        _ => prop.Value.GetRawText()
                    };
                }
            }
        }
        catch
        {
            // Giữ an toàn nếu Payload không phải JSON hợp lệ
        }

        return result;
    }

    public static string BuildHtmlEmail(string recipientName, string title, string message, string eventType)
    {
        var safeName = EscapeHtmlPreservingUnicode(string.IsNullOrWhiteSpace(recipientName) ? "bạn" : recipientName.Trim());
        var safeTitle = EscapeHtmlPreservingUnicode(title);
        var safeMessage = EscapeHtmlPreservingUnicode(message);
        var safeEventType = EscapeHtmlPreservingUnicode(eventType);

        return $$"""
            <!DOCTYPE html>
            <html lang="vi">
            <head>
                <meta charset="UTF-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1.0" />
                <title>{{safeTitle}}</title>
            </head>
            <body style="margin:0;padding:0;background-color:#f4f6f9;font-family:Arial,Helvetica,sans-serif;color:#1f2937;">
                <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="padding:32px 16px;">
                    <tr>
                        <td align="center">
                            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width:540px;background-color:#ffffff;border-radius:12px;padding:32px;box-shadow:0 4px 12px rgba(0,0,0,0.06);">
                                <tr>
                                    <td style="text-align:center;padding-bottom:16px;border-bottom:1px solid #e5e7eb;">
                                        <h2 style="margin:0;color:#2563eb;font-size:22px;">CampusJob</h2>
                                        <span style="display:inline-block;margin-top:6px;padding:4px 10px;font-size:11px;font-weight:700;color:#1d4ed8;background-color:#eff6ff;border-radius:999px;">
                                            {{safeEventType}}
                                        </span>
                                    </td>
                                </tr>
                                <tr>
                                    <td style="padding-top:20px;">
                                        <h3 style="margin:0 0 12px 0;font-size:18px;color:#111827;">{{safeTitle}}</h3>
                                        <p style="margin:0 0 14px 0;font-size:15px;line-height:1.6;">Xin chào <strong>{{safeName}}</strong>,</p>
                                        <p style="margin:0 0 24px 0;font-size:15px;line-height:1.6;color:#374151;background-color:#f8fafc;border-left:4px solid #2563eb;padding:14px 16px;border-radius:6px;">
                                            {{safeMessage}}
                                        </p>
                                        <p style="margin:0 0 16px 0;font-size:14px;color:#6b7280;line-height:1.5;">
                                            Vui lòng truy cập hệ thống <strong>CampusJob</strong> để xem chi tiết và thực hiện các thao tác tiếp theo.
                                        </p>
                                        <hr style="border:none;border-top:1px solid #e5e7eb;margin:24px 0;" />
                                        <p style="margin:0;font-size:12px;color:#9ca3af;line-height:1.5;text-align:center;">
                                            Email này được gửi tự động từ hệ thống thông báo CampusJob (Outbox Dispatcher).
                                        </p>
                                    </td>
                                </tr>
                            </table>
                        </td>
                    </tr>
                </table>
            </body>
            </html>
            """;
    }

    private static string EscapeHtmlPreservingUnicode(string? input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;

        return input
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;")
            .Replace("'", "&#39;");
    }
}
