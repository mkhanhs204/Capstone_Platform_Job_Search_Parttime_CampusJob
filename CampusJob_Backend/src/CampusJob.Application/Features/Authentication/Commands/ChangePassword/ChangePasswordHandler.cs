using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Authentication.Commands.ChangePassword;

public class ChangePasswordHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAuthSessionService _authSessionService;
    private readonly ITokenService? _tokenService;
    private readonly ICurrentUser? _currentUser;

    public ChangePasswordHandler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IAuthSessionService authSessionService,
        ITokenService? tokenService = null,
        ICurrentUser? currentUser = null)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _authSessionService = authSessionService;
        _tokenService = tokenService;
        _currentUser = currentUser;
    }

    public async Task<Result<ChangePasswordResultDto>> HandleAsync(
        ChangePasswordCommand command,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUser?.UserId;
        if (string.IsNullOrWhiteSpace(currentUserId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var currentSessionId = _currentUser?.SessionId;
        return await HandleInternalAsync(command, currentUserId, currentSessionId, cancellationToken);
    }

    public async Task<Result<ChangePasswordResultDto>> HandleAsync(
        ChangePasswordCommand command,
        string currentUserId,
        string? currentSessionId = null,
        CancellationToken cancellationToken = default)
    {
        return await HandleInternalAsync(command, currentUserId, currentSessionId, cancellationToken);
    }

    private async Task<Result<ChangePasswordResultDto>> HandleInternalAsync(
        ChangePasswordCommand command,
        string currentUserId,
        string? currentSessionId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentUserId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        AuthValidationRules.ValidateChangePassword(command);

        if (command.CurrentPassword == command.NewPassword)
            throw new AppException(ErrorCode.NewPasswordMustDiffer);

        var user = await _userRepository.GetByIdWithRoleAsync(currentUserId, cancellationToken)
            ?? throw new AppException(ErrorCode.AuthenticationRequired);

        if (user.AccountStatus != AccountStatus.Active)
            throw new AppException(ErrorCode.AccountBlockedOrInactive);

        var rateLimitKey = $"chgpw:{user.Id}";
        if (!await _authSessionService.IsLoginAllowedAsync(rateLimitKey, cancellationToken))
            throw new AppException(ErrorCode.LoginRateLimitExceeded);

        if (string.IsNullOrWhiteSpace(user.PasswordHash)
            || !_passwordHasher.VerifyPassword(command.CurrentPassword, user.PasswordHash))
        {
            await _authSessionService.RecordFailedLoginAsync(rateLimitKey, cancellationToken);
            throw new AppException(ErrorCode.CurrentPasswordIncorrect);
        }

        await _authSessionService.ClearFailedLoginAsync(rateLimitKey, cancellationToken);

        user.PasswordHash = _passwordHasher.HashPassword(command.NewPassword);
        user.UpdatedAtUtc = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // Nếu người dùng chọn giữ phiên trên thiết bị này VÀ có session hiện tại hợp lệ VÀ có ITokenService
        if (command.StaySignedIn && !string.IsNullOrWhiteSpace(currentSessionId) && _tokenService != null)
        {
            var nextVersion = await _authSessionService.RevokeOtherUserSessionsAsync(user.Id, currentSessionId, cancellationToken);
            var currentSession = await _authSessionService.GetSessionAsync(currentSessionId, cancellationToken);
            var rotatedRefresh = _tokenService.GenerateRefreshToken(currentSessionId, currentSession?.ExpiresAtUtc);
            var rotated = await _authSessionService.RotateRefreshTokenAsync(
                currentSessionId,
                currentSession?.RefreshTokenHash ?? "",
                rotatedRefresh.HashedToken,
                DateTime.UtcNow,
                cancellationToken);

            if (rotated)
            {
                var roleName = user.Role?.Name?.ToUpperInvariant() ?? "JOBSEEKER";
                var newAccessToken = _tokenService.GenerateAccessToken(user, roleName, currentSessionId, nextVersion);

                return Result<ChangePasswordResultDto>.Success(new ChangePasswordResultDto(
                    Message: "Đổi mật khẩu thành công. Các phiên đăng nhập trên thiết bị khác đã được đăng xuất.",
                    StayedSignedIn: true,
                    AccessToken: newAccessToken,
                    RefreshToken: rotatedRefresh.RawToken,
                    RefreshTokenExpiresAtUtc: rotatedRefresh.ExpiresAtUtc,
                    ExpiresInSeconds: _tokenService.AccessTokenExpirySeconds
                ));
            }
        }

        // Mặc định hoặc người dùng chọn không duy trì phiên: Đăng xuất toàn bộ thiết bị
        await _authSessionService.RevokeAllUserSessionsAsync(user.Id, cancellationToken);
        return Result<ChangePasswordResultDto>.Success(new ChangePasswordResultDto(
            Message: "Đổi mật khẩu thành công. Vui lòng đăng nhập lại.",
            StayedSignedIn: false
        ));
    }
}
