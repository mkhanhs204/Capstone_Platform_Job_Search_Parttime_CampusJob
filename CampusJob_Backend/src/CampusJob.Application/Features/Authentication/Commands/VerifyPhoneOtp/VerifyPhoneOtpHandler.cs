using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Authentication.Commands.VerifyPhoneOtp;

public class VerifyPhoneOtpHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuthSessionService _authSessionService;
    private readonly ICurrentUser? _currentUser;

    public VerifyPhoneOtpHandler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IAuthSessionService authSessionService,
        ICurrentUser? currentUser = null)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _authSessionService = authSessionService;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> HandleAsync(
        VerifyPhoneOtpCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!AuthValidationRules.IsValidPhone(command.PhoneNumber) || string.IsNullOrWhiteSpace(command.OtpCode))
            throw new AppException(ErrorCode.InvalidOrExpireOtp);

        var normalizedPhone = AuthValidationRules.NormalizeVietnamPhone(command.PhoneNumber);

        var isOtpValid = await _authSessionService.VerifyAndConsumeOtpAsync(
            normalizedPhone,
            OtpPurpose.PhoneVerification,
            command.OtpCode.Trim(),
            cancellationToken);

        if (!isOtpValid)
            throw new AppException(ErrorCode.InvalidOrExpireOtp);

        var currentUserId = _currentUser?.UserId;
        var user = !string.IsNullOrWhiteSpace(currentUserId)
            ? await _userRepository.GetByIdWithRoleAsync(currentUserId, cancellationToken)
            : await _userRepository.GetByPhoneNumberWithRoleAsync(normalizedPhone, cancellationToken);

        if (user is null)
            throw new AppException(ErrorCode.InvalidOrExpireOtp);

        if (user.AccountStatus is AccountStatus.Blocked or AccountStatus.Suspended or AccountStatus.Deactivated)
            throw new AppException(ErrorCode.AccountBlockedOrInactive);

        if (!string.IsNullOrWhiteSpace(currentUserId)
            && await _userRepository.ExistsByPhoneNumberAsync(normalizedPhone, excludeUserId: user.Id, cancellationToken))
        {
            throw new AppException(ErrorCode.PhoneAlreadyExists);
        }

        var nowUtc = DateTime.UtcNow;
        user.PhoneNumber = normalizedPhone;
        // Chỉ kích hoạt PendingVerification -> Active nếu email đã được xác minh; không cho phép Phone OTP bỏ qua Email OTP
        if (user.AccountStatus == AccountStatus.PendingVerification && user.EmailVerifiedAtUtc is not null)
        {
            user.AccountStatus = AccountStatus.Active;
        }
        user.UpdatedAtUtc = nowUtc;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _authSessionService.GetOrCreateUserAuthVersionAsync(user.Id, cancellationToken);

        return Result<string>.Success("Phone number verified successfully.");
    }
}
