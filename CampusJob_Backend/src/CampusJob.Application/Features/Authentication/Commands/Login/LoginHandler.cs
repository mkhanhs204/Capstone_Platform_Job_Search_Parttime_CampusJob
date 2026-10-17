using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Authentication.DTOs;
using CampusJob.Domain.Enums;
namespace CampusJob.Application.Features.Authentication.Commands.Login
{
    public class LoginHandler
    {
        private readonly IUserRepository _userRepository;
        private readonly IPasswordHasher _passwordHasher;
        private readonly ITokenService _tokenService;
        private readonly IAuthSessionService _authSessionService;

        public LoginHandler(IUserRepository userRepository, IPasswordHasher passwordHasher, ITokenService tokenService, IAuthSessionService authSessionService)
        {
            _userRepository = userRepository;
            _passwordHasher = passwordHasher;
            _tokenService = tokenService;
            _authSessionService = authSessionService;
        }

        public async Task<Result<AuthTokensResultDto>> HandleAsync(LoginCommand command, CancellationToken cancellationToken = default)
        {
            AuthValidationRules.ValidateLogin(command);
            var normalizedEmail = command.Email.Trim().ToLowerInvariant();

            if (!await _authSessionService.IsLoginAllowedAsync(normalizedEmail, cancellationToken)) throw new AppException(ErrorCode.LoginRateLimitExceeded);

            var user = await _userRepository.GetByEmailWithRoleAsync(normalizedEmail, cancellationToken);

            if (user == null || !_passwordHasher.VerifyPassword(command.Password, user.PasswordHash))
            {
                await _authSessionService.RecordFailedLoginAsync(normalizedEmail, cancellationToken);
                throw new AppException(ErrorCode.InvalidCredentials);
            }

            if (user.AccountStatus == AccountStatus.PendingVerification)
                throw new AppException(ErrorCode.AccountNotVerified);

            if (user.AccountStatus != AccountStatus.Active)
                throw new AppException(ErrorCode.AccountBlockedOrInactive);

            await _authSessionService.ClearFailedLoginAsync(normalizedEmail, cancellationToken);

            var authVersion = await _authSessionService.GetOrCreateUserAuthVersionAsync(user.Id, cancellationToken);

            var refreshToken = _tokenService.GeneratedRefreshToken();

            var roleName = user.Role.Name.ToUpperInvariant();

            var accessToken = _tokenService.GenerateAccessToken(user, roleName, refreshToken.SessionId, authVersion);

            var nowUtc = DateTime.UtcNow;

            await _authSessionService.CreateSessionAsync(new AuthSessionData(
                SessionId: refreshToken.SessionId,
                UserId: user.Id,
                RefreshTokenHash: refreshToken.HashedToken,
                ClientType: string.IsNullOrWhiteSpace(command.ClientType) ? "WEB" : command.ClientType.ToUpperInvariant(),
                AuthVersion: authVersion,
                IssuedAtUtc: nowUtc,
                ExpiresAtUtc: refreshToken.ExpiresAtUtc,
                LastRotatedAtUtc: nowUtc
                ), cancellationToken);

            return Result<AuthTokensResultDto>.Success(new AuthTokensResultDto(
            AccessToken: accessToken,
            RefreshToken: refreshToken.RawToken,
            ExpiresInSeconds: _tokenService.AccessTokenExpirySeconds,
            RefreshTokenExpiresAtUtc: refreshToken.ExpiresAtUtc,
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
