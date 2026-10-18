using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.Authentication.Commands.Logout
{
    public class LogoutHandler
    {
        private readonly IAuthSessionService _authSessionService;

        public LogoutHandler(IAuthSessionService authSessionService)
        {
            _authSessionService = authSessionService;
        }

        public async Task<Result<string>> HandleAsync(LogoutCommand command, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(command.UserId))
                throw new AppException(ErrorCode.AuthenticationRequired);

            if (command.LogoutAllDevices)
            {
                await _authSessionService.RevokeAllUserSessionsAsync(command.UserId, cancellationToken);
                return Result<string>.Success("Logged out from all devices successfully.");
            }

            if (!string.IsNullOrWhiteSpace(command.SessionId))
            {
                await _authSessionService.RevokeSessionAsync(command.SessionId, command.UserId, cancellationToken);
            }

            return Result<string>.Success("Logged out successfully.");
        }
    }
}
