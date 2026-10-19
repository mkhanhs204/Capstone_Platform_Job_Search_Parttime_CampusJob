using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Authentication.Commands.ForgotPassword;

public class ForgotPasswordHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IAuthSessionService _authSessionService;
    private readonly IEmailSender _emailSender;

    public ForgotPasswordHandler(
        IUserRepository userRepository,
        IAuthSessionService authSessionService,
        IEmailSender emailSender)
    {
        _userRepository = userRepository;
        _authSessionService = authSessionService;
        _emailSender = emailSender;
    }

    public async Task<Result<string>> HandleAsync(ForgotPasswordCommand command, CancellationToken cancellationToken = default)
    {
        AuthValidationRules.ValidateForgotPassword(command);

        var normalizedEmail = command.Email.Trim().ToLowerInvariant();
        var user = await _userRepository.GetByEmailWithRoleAsync(normalizedEmail, cancellationToken);

        // Không tiết lộ email có tồn tại hay không (SRS UC-09 A1)
        if (user != null && user.AccountStatus == AccountStatus.Active)
        {
            var otpCode = await _authSessionService.GenerateAndStoreOtpAsync(
                normalizedEmail,
                OtpPurpose.PasswordReset,
                cancellationToken);

            await _emailSender.SendEmailAsync(
                normalizedEmail,
                "[CampusJob] Mã khôi phục mật khẩu (OTP)",
                $"Xin chào {user.FullName}, mã OTP để đặt lại mật khẩu của bạn là: {otpCode} (hiệu lực 5 phút).",
                cancellationToken);
        }

        return Result<string>.Success("If an active account is associated with this email, a recovery code has been sent.");
    }
}
