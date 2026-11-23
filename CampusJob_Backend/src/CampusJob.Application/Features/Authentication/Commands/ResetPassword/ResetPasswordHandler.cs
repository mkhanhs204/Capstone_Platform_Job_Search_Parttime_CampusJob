using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Authentication.Commands.ResetPassword;

public class ResetPasswordHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAuthSessionService _authSessionService;

    public ResetPasswordHandler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IAuthSessionService authSessionService)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _authSessionService = authSessionService;
    }

    public async Task<Result<string>> HandleAsync(ResetPasswordCommand command, CancellationToken cancellationToken = default)
    {
        AuthValidationRules.ValidateResetPassword(command);

        var normalizedEmail = command.Email.Trim().ToLowerInvariant();

        var isOtpValid = await _authSessionService.VerifyAndConsumeOtpAsync(
            normalizedEmail,
            OtpPurpose.PasswordReset,
            command.OtpCode.Trim(),
            cancellationToken);

        if (!isOtpValid)
            throw new AppException(ErrorCode.InvalidOrExpireOtp);

        var user = await _userRepository.GetByEmailWithRoleAsync(normalizedEmail, cancellationToken)
            ?? throw new AppException(ErrorCode.InvalidOrExpireOtp);

        if (user.AccountStatus is AccountStatus.Blocked or AccountStatus.Suspended or AccountStatus.Deactivated)
            throw new AppException(ErrorCode.AccountBlockedOrInactive);

        // Tăng auth_version để thu hồi mọi thiết bị đang đăng nhập bằng mật khẩu cũ
        await _authSessionService.RevokeAllUserSessionsAsync(user.Id, cancellationToken);

        user.PasswordHash = _passwordHasher.HashPassword(command.NewPassword);
        user.UpdatedAtUtc = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<string>.Success("Your password has been reset successfully. Please sign in with your new password.");
    }
}
