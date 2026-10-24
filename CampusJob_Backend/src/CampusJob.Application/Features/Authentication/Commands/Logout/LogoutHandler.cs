using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.Authentication.Commands.Logout
{
    public class LogoutHandler
    {
        private readonly IAuthSessionService _authSessionService;
        private readonly ICurrentUser? _currentUser;

        public LogoutHandler(IAuthSessionService authSessionService, ICurrentUser? currentUser = null)
        {
            _authSessionService = authSessionService;
            _currentUser = currentUser;
        }

        public async Task<Result<string>> HandleAsync(LogoutCommand command, CancellationToken cancellationToken = default)
        {
            var userId = !string.IsNullOrWhiteSpace(command.UserId)
                ? command.UserId
                : _currentUser?.UserId;

            if (string.IsNullOrWhiteSpace(userId))
                throw new AppException(ErrorCode.AuthenticationRequired);

            if (command.LogoutAllDevices)
            {
                await _authSessionService.RevokeAllUserSessionsAsync(userId, cancellationToken);
                return Result<string>.Success("Logged out from all devices successfully.");
            }

            if (!string.IsNullOrWhiteSpace(command.SessionId))
            {
                await _authSessionService.RevokeSessionAsync(command.SessionId, userId, cancellationToken);
            }

            return Result<string>.Success("Logged out successfully.");
        }
    }
}
