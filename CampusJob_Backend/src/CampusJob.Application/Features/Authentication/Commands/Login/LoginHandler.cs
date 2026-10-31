using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Authentication.DTOs;
using CampusJob.Domain.Enums;
using CampusJob.Application.Features.Authentication.Services;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Logging;
using CampusJob.Domain.Entities;
namespace CampusJob.Application.Features.Authentication.Commands.Login
{
    public class LoginHandler
    {
        private readonly IUserRepository _userRepository;
        private readonly IPasswordHasher _passwordHasher;
        private readonly ITokenService _tokenService;
        private readonly IAuthSessionService _authSessionService;
        private readonly ISystemAudit? _audit;

        public LoginHandler(IUserRepository userRepository, IPasswordHasher passwordHasher, ITokenService tokenService, IAuthSessionService authSessionService, ISystemAudit? audit = null)
        {
            _userRepository = userRepository;
            _passwordHasher = passwordHasher;
            _tokenService = tokenService;
            _authSessionService = authSessionService;
            _audit = audit;
        }

        public async Task<Result<AuthTokensResultDto>> HandleAsync(LoginCommand command, CancellationToken cancellationToken = default)
        {
            AuthValidationRules.ValidateLogin(command);
            var normalizedEmail = command.Email.Trim().ToLowerInvariant();

            if (!await _authSessionService.IsLoginAllowedAsync(normalizedEmail, cancellationToken))
            {
                var limited = new AppException(ErrorCode.LoginRateLimitExceeded);
                await RecordFailureAsync(limited, null);
                throw limited;
            }

            var user = await _userRepository.GetByEmailWithRoleAsync(normalizedEmail, cancellationToken);

            if (user == null
                || string.IsNullOrWhiteSpace(user.PasswordHash)
                || !_passwordHasher.VerifyPassword(command.Password, user.PasswordHash))
            {
                await _authSessionService.RecordFailedLoginAsync(normalizedEmail, cancellationToken);
                var invalid = new AppException(ErrorCode.InvalidCredentials);
                await RecordFailureAsync(invalid, user);
                throw invalid;
            }

            try { AuthSignIn.EnsureActive(user); }
            catch (AppException exception) { await RecordFailureAsync(exception, user); throw; }
            await _authSessionService.ClearFailedLoginAsync(normalizedEmail, cancellationToken);
            return Result<AuthTokensResultDto>.Success(await AuthSignIn.CreateAsync(
                user, command.ClientType, _tokenService, _authSessionService, cancellationToken));
        }

        private async Task RecordFailureAsync(AppException exception, User? user)
        {
            if (_audit is null) return;
            var metadata = (AuditLog.Current ?? new()) with { ActorId = user?.Id, ActorName = user?.FullName ?? user?.Username };
            var log = AuditLog.Create(exception.ErrorCode == ErrorCode.InvalidCredentials ? "LOGIN_FAILED" : "LOGIN_REJECTED",
                "Đăng nhập không thành công.", new { errorCode = exception.ErrorCode.Code, reason = exception.ErrorCode.Message },
                SystemLogCategory.Authentication, SystemLogLevel.Warning, metadata: metadata);
            log.StatusCode = exception.ErrorCode.Type == ErrorType.Forbidden ? 403 : 401;
            await _audit.WriteAsync(log, CancellationToken.None);
            exception.Data["SystemAudit.Recorded"] = true;
        }
    }
}
