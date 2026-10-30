using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Authentication.Commands.ResendOtp
{
    public class ResendOtpHandler
    {
        private readonly IUserRepository _userRepository;
        private readonly IAuthSessionService _authSessionService;
        private readonly IEmailSender _emailSender;

        public ResendOtpHandler(IUserRepository userRepository, IAuthSessionService authSessionService, IEmailSender emailSender)
        {
            _userRepository = userRepository;
            _authSessionService = authSessionService;
            _emailSender = emailSender;
        }

        public async Task<Result<string>> HandleAsync(ResendOtpCommand command, CancellationToken cancellationToken = default)
        {
            AuthValidationRules.ValidateResendOtp(command);

            var normalizedEmail = command.Email.Trim().ToLowerInvariant();

            var user = await _userRepository.GetByEmailWithRoleAsync(normalizedEmail, cancellationToken);

            if (user != null && (user.AccountStatus == AccountStatus.PendingVerification ||
                (user.AccountStatus == AccountStatus.Active && user.EmailVerifiedAtUtc == null)))
            {
                var otp = await _authSessionService.GenerateAndStoreOtpAsync(normalizedEmail, OtpPurpose.EmailVerification, cancellationToken);

                await _emailSender.SendOtpEmailAsync(
                    normalizedEmail,
                    user.FullName,
                    otp,
                    OtpPurpose.EmailVerification,
                    cancellationToken);
            }

            return Result<string>.Success("If your account is pending verification, a new OTP has been sent.");
        }
    }
}
