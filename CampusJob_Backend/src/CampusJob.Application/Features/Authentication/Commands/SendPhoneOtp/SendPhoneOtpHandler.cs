using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Authentication.Commands.SendPhoneOtp;

public class SendPhoneOtpHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuthSessionService _authSessionService;
    private readonly ISmsSender _smsSender;
    private readonly ICurrentUser? _currentUser;

    public SendPhoneOtpHandler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IAuthSessionService authSessionService,
        ISmsSender smsSender,
        ICurrentUser? currentUser = null)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _authSessionService = authSessionService;
        _smsSender = smsSender;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> HandleAsync(
        SendPhoneOtpCommand command,
        CancellationToken cancellationToken = default)
    {
        AuthValidationRules.ValidateSendPhoneOtp(command);

        var normalizedPhone = AuthValidationRules.NormalizeVietnamPhone(command.PhoneNumber);
        var currentUserId = _currentUser?.UserId;

        if (!string.IsNullOrWhiteSpace(currentUserId))
        {
            var user = await _userRepository.GetByIdWithRoleAsync(currentUserId, cancellationToken)
                ?? throw new AppException(ErrorCode.AuthenticationRequired);

            if (await _userRepository.ExistsByPhoneNumberAsync(normalizedPhone, excludeUserId: currentUserId, cancellationToken))
                throw new AppException(ErrorCode.PhoneAlreadyExists);

            if (string.Equals(user.PhoneNumber, normalizedPhone, StringComparison.Ordinal)
                && user.PhoneVerifiedAtUtc.HasValue
                && user.AccountStatus == AccountStatus.Active)
            {
                throw new AppException(ErrorCode.PhoneAlreadyVerified);
            }

            if (!string.Equals(user.PhoneNumber, normalizedPhone, StringComparison.Ordinal))
            {
                user.PhoneNumber = normalizedPhone;
                user.PhoneVerifiedAtUtc = null;
                user.UpdatedAtUtc = DateTime.UtcNow;
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }

            var otpCode = await _authSessionService.GenerateAndStoreOtpAsync(
                normalizedPhone,
                OtpPurpose.PhoneVerification,
                cancellationToken);

            await _smsSender.SendOtpSmsAsync(
                normalizedPhone,
                otpCode,
                OtpPurpose.PhoneVerification,
                cancellationToken);

            return Result<string>.Success("Verification OTP has been sent to your phone number.");
        }

        var existingUser = await _userRepository.GetByPhoneNumberWithRoleAsync(normalizedPhone, cancellationToken);
        if (existingUser != null && (existingUser.AccountStatus == AccountStatus.PendingVerification || !existingUser.PhoneVerifiedAtUtc.HasValue))
        {
            var otpCode = await _authSessionService.GenerateAndStoreOtpAsync(
                normalizedPhone,
                OtpPurpose.PhoneVerification,
                cancellationToken);

            await _smsSender.SendOtpSmsAsync(
                normalizedPhone,
                otpCode,
                OtpPurpose.PhoneVerification,
                cancellationToken);
        }

        return Result<string>.Success("If a pending or unverified account is associated with this phone number, a verification OTP has been sent.");
    }
}
