using System.Net;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ResendSdk = global::Resend;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Infrastructure.Logging;

namespace CampusJob.Infrastructure.Integrations.Resend;

public class ResendEmailSender : IEmailSender
{
    private readonly ResendSdk.IResend _resend;
    private readonly ResendSettings _settings;
    private readonly ILogger<ResendEmailSender> _logger;
    private readonly ISystemAudit? _audit;

    public ResendEmailSender(
        ResendSdk.IResend resend,
        IOptions<ResendSettings> settings,
        ILogger<ResendEmailSender> logger,
        ISystemAudit? audit = null)
    {
        _resend = resend;
        _settings = settings.Value;
        _logger = logger;
        _audit = audit;
    }

    public async Task SendEmailAsync(
        string to,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_settings.ApiKey))
        {
            await ExternalAudit.FailureAsync(_audit, "Resend", "SendEmail", "NOT_CONFIGURED", attempt: 0);
            _logger.LogError("Resend API key is not configured.");
            throw new AppException(ErrorCode.EmailSendingFailed);
        }

        var fromAddress = string.IsNullOrWhiteSpace(_settings.FromName)
            ? _settings.FromEmail
            : $"{_settings.FromName} <{_settings.FromEmail}>";

        var message = new ResendSdk.EmailMessage
        {
            From = fromAddress,
            Subject = subject,
            HtmlBody = htmlBody
        };
        message.To.Add(to);

        try
        {
            var response = await ExternalAudit.RunAsync(_audit, "Resend", "SendEmail",
                () => _resend.EmailSendAsync(message, cancellationToken), cancellationToken);
            _logger.LogInformation(
                "📧 Resend email sent successfully to {To} | Subject: {Subject} | EmailId: {EmailId}",
                to,
                subject,
                response.Content);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "❌ Failed to send email via Resend to {To} | Subject: {Subject}",
                to,
                subject);
            throw new AppException(ErrorCode.EmailSendingFailed);
        }
    }

    public async Task SendOtpEmailAsync(
        string to,
        string? recipientName,
        string otpCode,
        OtpPurpose purpose,
        CancellationToken cancellationToken = default)
    {
        var safeName = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(recipientName) ? "bạn" : recipientName.Trim());
        var safeOtp = WebUtility.HtmlEncode(otpCode.Trim());

        var (subject, heading, description) = purpose switch
        {
            OtpPurpose.PasswordReset => (
                "[CampusJob] Mã khôi phục mật khẩu (OTP)",
                "Yêu cầu đặt lại mật khẩu",
                "Bạn vừa yêu cầu đặt lại mật khẩu cho tài khoản CampusJob. Vui lòng sử dụng mã OTP bên dưới để hoàn tất quá trình đặt lại mật khẩu:"
            ),
            _ => (
                "[CampusJob] Mã xác thực tài khoản (OTP)",
                "Xác thực địa chỉ Email của bạn",
                "Cảm ơn bạn đã đăng ký tài khoản tại CampusJob. Vui lòng nhập mã OTP bên dưới để kích hoạt tài khoản của bạn:"
            )
        };

        var htmlBody = $$"""
            <!DOCTYPE html>
            <html lang="vi">
            <head>
                <meta charset="UTF-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1.0" />
                <title>{{subject}}</title>
            </head>
            <body style="margin:0;padding:0;background-color:#f4f6f9;font-family:Arial,Helvetica,sans-serif;color:#1f2937;">
                <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="padding:32px 16px;">
                    <tr>
                        <td align="center">
                            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width:520px;background-color:#ffffff;border-radius:12px;padding:32px;box-shadow:0 4px 12px rgba(0,0,0,0.06);">
                                <tr>
                                    <td style="text-align:center;padding-bottom:16px;">
                                        <h2 style="margin:0;color:#2563eb;font-size:22px;">CampusJob</h2>
                                    </td>
                                </tr>
                                <tr>
                                    <td>
                                        <h3 style="margin:0 0 12px 0;font-size:18px;color:#111827;">{{heading}}</h3>
                                        <p style="margin:0 0 16px 0;font-size:15px;line-height:1.6;">Xin chào <strong>{{safeName}}</strong>,</p>
                                        <p style="margin:0 0 24px 0;font-size:15px;line-height:1.6;color:#4b5563;">{{description}}</p>
                                        <div style="text-align:center;margin:24px 0;">
                                            <span style="display:inline-block;padding:14px 28px;font-size:28px;font-weight:700;letter-spacing:6px;color:#1d4ed8;background-color:#eff6ff;border:1px dashed #93c5fd;border-radius:8px;">
                                                {{safeOtp}}
                                            </span>
                                        </div>
                                        <p style="margin:0 0 12px 0;font-size:14px;color:#6b7280;text-align:center;">
                                            Mã xác thực có hiệu lực trong vòng <strong>5 phút</strong>.
                                        </p>
                                        <hr style="border:none;border-top:1px solid #e5e7eb;margin:24px 0;" />
                                        <p style="margin:0;font-size:12px;color:#9ca3af;line-height:1.5;">
                                            Vì lý do bảo mật, tuyệt đối không chia sẻ mã này cho bất kỳ ai. Nếu bạn không thực hiện yêu cầu này, vui lòng bỏ qua email này.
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

        await SendEmailAsync(to, subject, htmlBody, cancellationToken);
    }

    public async Task SendPaymentBillEmailAsync(
        PaymentBillEmailModel bill,
        CancellationToken cancellationToken = default)
    {
        var safeName = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(bill.RecipientName) ? "Quý khách" : bill.RecipientName.Trim());
        var safeCompany = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(bill.CompanyName) ? "Nhà tuyển dụng" : bill.CompanyName.Trim());
        var safePackageName = WebUtility.HtmlEncode(bill.PackageName.Trim());
        var safeReference = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(bill.TransactionReference) ? "PayOS VietQR" : bill.TransactionReference.Trim());
        var formattedAmount = string.Format(System.Globalization.CultureInfo.GetCultureInfo("vi-VN"), "{0:N0}", bill.AmountPaid);
        var paidAtVn = bill.PaidAtUtc.AddHours(7).ToString("dd/MM/yyyy HH:mm:ss");

        var subject = $"[CampusJob] Hóa đơn thanh toán gói dịch vụ #{bill.OrderCode}";

        var htmlBody = $$"""
            <!DOCTYPE html>
            <html lang="vi">
            <head>
                <meta charset="UTF-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1.0" />
                <title>{{subject}}</title>
            </head>
            <body style="margin:0;padding:0;background-color:#f4f6f9;font-family:Arial,Helvetica,sans-serif;color:#1f2937;">
                <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="padding:32px 16px;">
                    <tr>
                        <td align="center">
                            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width:580px;background-color:#ffffff;border-radius:12px;padding:32px;box-shadow:0 4px 12px rgba(0,0,0,0.06);">
                                <tr>
                                    <td style="text-align:center;padding-bottom:16px;border-bottom:1px solid #e5e7eb;">
                                        <h2 style="margin:0 0 8px 0;color:#2563eb;font-size:24px;">CampusJob</h2>
                                        <span style="display:inline-block;padding:6px 14px;font-size:12px;font-weight:700;color:#15803d;background-color:#dcfce7;border-radius:999px;letter-spacing:0.5px;">
                                            HÓA ĐƠN THANH TOÁN THÀNH CÔNG
                                        </span>
                                    </td>
                                </tr>
                                <tr>
                                    <td style="padding-top:20px;">
                                        <p style="margin:0 0 12px 0;font-size:15px;line-height:1.6;">
                                            Xin chào <strong>{{safeName}}</strong> ({{safeCompany}}),
                                        </p>
                                        <p style="margin:0 0 20px 0;font-size:15px;line-height:1.6;color:#4b5563;">
                                            Cảm ơn bạn đã sử dụng dịch vụ của <strong>CampusJob</strong>. Giao dịch mua gói đăng tin tuyển dụng của bạn đã được xác nhận thanh toán thành công và hạn mức đã được cộng vào tài khoản.
                                        </p>

                                        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background-color:#f8fafc;border:1px solid #e2e8f0;border-radius:8px;padding:16px;margin-bottom:20px;">
                                            <tr>
                                                <td colspan="2" style="padding-bottom:10px;border-bottom:1px dashed #cbd5e1;font-size:14px;font-weight:700;color:#0f172a;">
                                                    THÔNG TIN ĐƠN HÀNG
                                                </td>
                                            </tr>
                                            <tr>
                                                <td style="padding:8px 0 4px 0;font-size:14px;color:#64748b;">Mã đơn hàng:</td>
                                                <td style="padding:8px 0 4px 0;font-size:14px;font-weight:700;color:#0f172a;text-align:right;">#{{bill.OrderCode}}</td>
                                            </tr>
                                            <tr>
                                                <td style="padding:4px 0;font-size:14px;color:#64748b;">Mã tham chiếu GD:</td>
                                                <td style="padding:4px 0;font-size:14px;color:#0f172a;text-align:right;">{{safeReference}}</td>
                                            </tr>
                                            <tr>
                                                <td style="padding:4px 0;font-size:14px;color:#64748b;">Thời gian thanh toán:</td>
                                                <td style="padding:4px 0;font-size:14px;color:#0f172a;text-align:right;">{{paidAtVn}} (GMT+7)</td>
                                            </tr>
                                            <tr>
                                                <td style="padding:4px 0;font-size:14px;color:#64748b;">Phương thức:</td>
                                                <td style="padding:4px 0;font-size:14px;color:#0f172a;text-align:right;">Chuyển khoản VietQR (PayOS)</td>
                                            </tr>
                                            <tr>
                                                <td style="padding:4px 0 0 0;font-size:14px;color:#64748b;">Trạng thái:</td>
                                                <td style="padding:4px 0 0 0;font-size:14px;font-weight:700;color:#16a34a;text-align:right;">ĐÃ THANH TOÁN (PAID)</td>
                                            </tr>
                                        </table>

                                        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="border:1px solid #e2e8f0;border-radius:8px;padding:16px;margin-bottom:20px;">
                                            <tr>
                                                <td colspan="2" style="padding-bottom:10px;border-bottom:1px solid #e2e8f0;font-size:14px;font-weight:700;color:#0f172a;">
                                                    CHI TIẾT GÓI DỊCH VỤ
                                                </td>
                                            </tr>
                                            <tr>
                                                <td style="padding:10px 0 4px 0;font-size:14px;color:#64748b;">Tên gói dịch vụ:</td>
                                                <td style="padding:10px 0 4px 0;font-size:14px;font-weight:700;color:#1d4ed8;text-align:right;">{{safePackageName}}</td>
                                            </tr>
                                            <tr>
                                                <td style="padding:4px 0;font-size:14px;color:#64748b;">Lượt đăng tin thường cộng thêm:</td>
                                                <td style="padding:4px 0;font-size:14px;font-weight:600;color:#0f172a;text-align:right;">+{{bill.NormalPostsAdded}} lượt</td>
                                            </tr>
                                            <tr>
                                                <td style="padding:4px 0 10px 0;font-size:14px;color:#64748b;">Lượt đăng tin gấp cộng thêm:</td>
                                                <td style="padding:4px 0 10px 0;font-size:14px;font-weight:600;color:#0f172a;text-align:right;">+{{bill.UrgentPostsAdded}} lượt</td>
                                            </tr>
                                            <tr>
                                                <td style="padding-top:10px;border-top:1px solid #e2e8f0;font-size:15px;font-weight:700;color:#0f172a;">TỔNG THANH TOÁN:</td>
                                                <td style="padding-top:10px;border-top:1px solid #e2e8f0;font-size:18px;font-weight:700;color:#2563eb;text-align:right;">{{formattedAmount}} VNĐ</td>
                                            </tr>
                                        </table>

                                        <div style="background-color:#eff6ff;border:1px solid #bfdbfe;border-radius:8px;padding:14px 16px;margin-bottom:24px;">
                                            <p style="margin:0 0 6px 0;font-size:13px;font-weight:700;color:#1e40af;">
                                                SỐ DƯ HẠN MỨC ĐĂNG TIN HIỆN TẠI CỦA BẠN:
                                            </p>
                                            <p style="margin:0;font-size:14px;color:#1e3a8a;">
                                                • Tin thường khả dụng: <strong>{{bill.TotalNormalPostsRemaining}} lượt</strong><br />
                                                • Tin tuyển gấp khả dụng: <strong>{{bill.TotalUrgentPostsRemaining}} lượt</strong>
                                            </p>
                                        </div>

                                        <hr style="border:none;border-top:1px solid #e5e7eb;margin:20px 0;" />
                                        <p style="margin:0;font-size:12px;color:#9ca3af;line-height:1.5;text-align:center;">
                                            Đây là hóa đơn điện tử được gửi tự động từ hệ thống CampusJob.<br />
                                            Nếu cần hỗ trợ về giao dịch, vui lòng liên hệ đội ngũ quản trị CampusJob và cung cấp mã đơn hàng <strong>#{{bill.OrderCode}}</strong>.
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

        await SendEmailAsync(bill.ToEmail, subject, htmlBody, cancellationToken);
    }
}
