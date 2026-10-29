using CampusJob.Application.Abstractions.Security;

namespace CampusJob.Application.Abstractions.ExternalServices;

public interface ISmsSender
{
    Task SendSmsAsync(
        string phoneNumber,
        string message,
        CancellationToken cancellationToken = default);

    Task SendOtpSmsAsync(
        string phoneNumber,
        string otpCode,
        OtpPurpose purpose,
        CancellationToken cancellationToken = default);
}
