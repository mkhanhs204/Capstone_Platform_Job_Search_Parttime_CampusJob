using System.Net;
using System.Net.Mail;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Infrastructure.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.Integrations.Smtp;

/// <summary>
/// Dịch vụ gửi email qua Gmail SMTP (NS-03).
/// Có thể sử dụng thay thế hoặc song song với ResendEmailSender khi cấu hình Smtp:Enabled = true.
/// </summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly SmtpSettings _settings;
    private readonly ILogger<SmtpEmailSender> _logger;
    private readonly ISystemAudit? _audit;

    public SmtpEmailSender(
        IOptions<SmtpSettings> settings,
        ILogger<SmtpEmailSender> logger,
        ISystemAudit? audit = null)
    {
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
        if (string.IsNullOrWhiteSpace(_settings.Host) ||
            string.IsNullOrWhiteSpace(_settings.Username) ||
            string.IsNullOrWhiteSpace(_settings.Password))
        {
            await ExternalAudit.FailureAsync(_audit, "Smtp", "SendEmail", "NOT_CONFIGURED", attempt: 0);
            _logger.LogError("SMTP configuration (Host, Username, or Password) is missing.");
            throw new AppException(ErrorCode.EmailSendingFailed);
        }

        var fromEmail = string.IsNullOrWhiteSpace(_settings.FromEmail)
            ? _settings.Username
            : _settings.FromEmail;

        var fromName = string.IsNullOrWhiteSpace(_settings.FromName)
            ? "CampusJob"
            : _settings.FromName;

        using var mailMessage = new MailMessage
        {
            From = new MailAddress(fromEmail.Trim(), fromName.Trim()),
            Subject = subject,
            Body = htmlBody,
            IsBodyHtml = true
        };
        mailMessage.To.Add(new MailAddress(to.Trim()));

        using var smtpClient = new SmtpClient(_settings.Host.Trim(), _settings.Port > 0 ? _settings.Port : 587)
        {
            EnableSsl = _settings.EnableSsl,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(_settings.Username.Trim(), _settings.Password),
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = (_settings.TimeoutSeconds > 0 ? _settings.TimeoutSeconds : 15) * 1000
        };

        try
        {
            await ExternalAudit.RunAsync(_audit, "Smtp", "SendEmail", async () =>
            {
                await smtpClient.SendMailAsync(mailMessage, cancellationToken);
                return true;
            }, cancellationToken);

            _logger.LogInformation(
                "📧 SMTP email sent successfully to {To} | Subject: {Subject}",
                to,
                subject);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "❌ Failed to send email via SMTP ({Host}:{Port}) to {To} | Subject: {Subject}",
                _settings.Host,
                _settings.Port,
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

    public Task SendPaymentBillEmailAsync(
        PaymentBillEmailModel bill,
        CancellationToken cancellationToken = default)
    {
        var (subject, htmlBody) = PaymentBillEmailTemplate.Create(bill);
        return SendEmailAsync(bill.ToEmail, subject, htmlBody, cancellationToken);
    }
}
