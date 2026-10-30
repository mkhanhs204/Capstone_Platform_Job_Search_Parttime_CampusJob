using CampusJob.Application.Abstractions.Security;

namespace CampusJob.Application.Abstractions.ExternalServices;

public record PaymentBillEmailModel(
    string ToEmail,
    string? RecipientName,
    string? CompanyName,
    long OrderCode,
    string PackageName,
    decimal AmountPaid,
    int NormalPostsAdded,
    int UrgentPostsAdded,
    int TotalNormalPostsRemaining,
    int TotalUrgentPostsRemaining,
    DateTime PaidAtUtc,
    string? TransactionReference = null
);

public interface IEmailSender
{
    Task SendEmailAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default);

    Task SendOtpEmailAsync(
        string to,
        string? recipientName,
        string otpCode,
        OtpPurpose purpose,
        CancellationToken cancellationToken = default);

    Task SendPaymentBillEmailAsync(
        PaymentBillEmailModel bill,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
