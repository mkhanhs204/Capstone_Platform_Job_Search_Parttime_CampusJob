using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Authentication.Commands.ResendOtp
{
    public class ResendOtpHandler
    {
        private readonly IUserRepository _userRepository;
        private readonly IAuthSessionService _authSessionService;
        private readonly IEmailSender _emailSender;
        private readonly ISmsSender? _smsSender;

        public ResendOtpHandler(
            IUserRepository userRepository,
            IAuthSessionService authSessionService,
            IEmailSender emailSender,
            ISmsSender? smsSender = null)
        {
            _userRepository = userRepository;
            _authSessionService = authSessionService;
            _emailSender = emailSender;
            _smsSender = smsSender;
        }

        public async Task<Result<string>> HandleAsync(ResendOtpCommand command, CancellationToken cancellationToken = default)
        {
            AuthValidationRules.ValidateResendOtp(command);

            var normalizedEmail = command.Email.Trim().ToLowerInvariant();
            var otpChannel = string.IsNullOrWhiteSpace(command.OtpChannel) ? "EMAIL" : command.OtpChannel.Trim().ToUpperInvariant();

            var user = await _userRepository.GetByEmailWithRoleAsync(normalizedEmail, cancellationToken);

            if (user != null && (user.AccountStatus == AccountStatus.PendingVerification ||
                (user.AccountStatus == AccountStatus.Active && user.EmailVerifiedAtUtc == null)))
            {
                if (otpChannel == "SMS")
                {
                    if (string.IsNullOrWhiteSpace(user.PhoneNumber))
                        throw new AppException(ErrorCode.PhoneNumberRequiredForSmsOtp);

                    if (_smsSender is null)
                        throw new AppException(ErrorCode.SmsSendingFailed);

                    var normalizedPhone = AuthValidationRules.NormalizeVietnamPhone(user.PhoneNumber);
                    var smsOtp = await _authSessionService.GenerateAndStoreOtpAsync(normalizedPhone, OtpPurpose.PhoneVerification, cancellationToken);

                    await _smsSender.SendOtpSmsAsync(
                        normalizedPhone,
                        smsOtp,
                        OtpPurpose.PhoneVerification,
                        cancellationToken);
                }
                else
                {
                    var otp = await _authSessionService.GenerateAndStoreOtpAsync(normalizedEmail, OtpPurpose.EmailVerification, cancellationToken);

                    await _emailSender.SendOtpEmailAsync(
                        normalizedEmail,
                        user.FullName,
                        otp,
                        OtpPurpose.EmailVerification,
                        cancellationToken);
                }
            }

            return Result<string>.Success("If your account is pending verification, a new OTP has been sent.");
        }
    }
}
