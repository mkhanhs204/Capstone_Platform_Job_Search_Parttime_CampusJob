using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Authentication.DTOs;
using CampusJob.Domain.Enums;
using CampusJob.Application.Features.Authentication.Services;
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

            if (user == null
                || string.IsNullOrWhiteSpace(user.PasswordHash)
                || !_passwordHasher.VerifyPassword(command.Password, user.PasswordHash))
            {
                await _authSessionService.RecordFailedLoginAsync(normalizedEmail, cancellationToken);
                throw new AppException(ErrorCode.InvalidCredentials);
            }

            AuthSignIn.EnsureActive(user);
            await _authSessionService.ClearFailedLoginAsync(normalizedEmail, cancellationToken);
            return Result<AuthTokensResultDto>.Success(await AuthSignIn.CreateAsync(
                user, command.ClientType, _tokenService, _authSessionService, cancellationToken));
        }
    }
}
