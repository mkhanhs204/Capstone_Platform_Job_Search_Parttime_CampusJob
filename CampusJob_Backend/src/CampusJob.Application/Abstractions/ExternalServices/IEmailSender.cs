using CampusJob.Application.Abstractions.Security;

namespace CampusJob.Application.Abstractions.ExternalServices;

public interface IEmailSender
{
    Task SendEmailAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default);

    Task SendOtpEmailAsync(
        string to,
        string? recipientName,
        string otpCode,
        OtpPurpose purpose,
        CancellationToken cancellationToken = default);
}
