using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Authentication.DTOs;
using CampusJob.Domain.Enums;
using System.Security.Cryptography;
using System.Text;

namespace CampusJob.Application.Features.Authentication.Commands.RefreshToken
{
    public class RefreshTokenHandler
    {
        private readonly IUserRepository _userRepository;
        private readonly ITokenService _tokenService;
        private readonly IAuthSessionService _authSessionService;

        public RefreshTokenHandler(IUserRepository userRepository, ITokenService tokenService, IAuthSessionService authSessionService)
        {
            _userRepository = userRepository;
            _tokenService = tokenService;
            _authSessionService = authSessionService;
        }

        private static bool FixedTimeHashEquals(string? left, string? right)
        {
            if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right))
                return false;

            var leftBytes = Encoding.UTF8.GetBytes(left);
            var rightBytes = Encoding.UTF8.GetBytes(right);
            return leftBytes.Length == rightBytes.Length
                && CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
        }

        public async Task<Result<AuthTokensResultDto>> HandleAsync(RefreshTokenCommand command, CancellationToken cancellationToken = default)
        {
            if (!_tokenService.TryParseRefreshToken(command.RefreshToken, out var sessionId, out var incomingHash))
                throw new AppException(ErrorCode.InvalidToken);

            var session = await _authSessionService.GetSessionAsync(sessionId, cancellationToken);
            var nowUtc = DateTime.UtcNow;

            if (session == null || session.ExpiresAtUtc < nowUtc)
                throw new AppException(ErrorCode.TokenExpired);

            // Xác thực hash trước khi truy vấn DB (chống status oracle 403) và phân biệt
            // token cũ bị dùng lại (reuse -> thu hồi phiên) với secret ngẫu nhiên giả mạo (chống DoS phiên).
            if (!FixedTimeHashEquals(session.RefreshTokenHash, incomingHash))
            {
                if (FixedTimeHashEquals(session.PreviousRefreshTokenHash, incomingHash))
                {
                    await _authSessionService.RevokeSessionAsync(sessionId, session.UserId, cancellationToken);
                }
                throw new AppException(ErrorCode.InvalidToken);
            }

            var currentAuthVersion = await _authSessionService.GetOrCreateUserAuthVersionAsync(session.UserId, cancellationToken);

            if (session.AuthVersion != currentAuthVersion)
            {
                await _authSessionService.RevokeSessionAsync(sessionId, session.UserId, cancellationToken);
                throw new AppException(ErrorCode.TokenExpired);
            }

            var user = await _userRepository.GetByIdWithRoleAsync(session.UserId, cancellationToken);
            if (user == null || user.AccountStatus != AccountStatus.Active)
            {
                await _authSessionService.RevokeSessionAsync(sessionId, session.UserId, cancellationToken);
                throw new AppException(ErrorCode.AccountBlockedOrInactive);
            }

            // Sinh Refresh Token mới nhưng giữ nguyên SessionId và ExpiresAtUtc 7 ngày ban đầu
            var rotatedRefresh = _tokenService.GenerateRefreshToken(sessionId, session.ExpiresAtUtc);

            var rotatedSuccess = await _authSessionService.RotateRefreshTokenAsync(
                sessionId,
                expectedOldHash: incomingHash,
                newHash: rotatedRefresh.HashedToken,
                nowUtc: nowUtc,
                cancellationToken: cancellationToken);

            if (!rotatedSuccess)
            {
                // Phát hiện Refresh Token cũ bị mang ra dùng lại trong race condition -> Xóa phiên
                await _authSessionService.RevokeSessionAsync(sessionId, session.UserId, cancellationToken);
                throw new AppException(ErrorCode.InvalidToken);
            }

            var roleName = user.Role.Name.ToUpperInvariant();
            var newAccessToken = _tokenService.GenerateAccessToken(user, roleName, sessionId, currentAuthVersion);

            return Result<AuthTokensResultDto>.Success(new AuthTokensResultDto(
                AccessToken: newAccessToken,
                RefreshToken: rotatedRefresh.RawToken,
                ExpiresInSeconds: _tokenService.AccessTokenExpirySeconds,
                RefreshTokenExpiresAtUtc: rotatedRefresh.ExpiresAtUtc,
                User: new UserAuthDto(
                    user.Id,
                    user.Username,
                    user.Email,
                    user.FullName,
                    roleName,
                    user.AccountStatus.ToString().ToUpperInvariant(),
                    user.AvatarUrl)
            ));



        }
    }
}
