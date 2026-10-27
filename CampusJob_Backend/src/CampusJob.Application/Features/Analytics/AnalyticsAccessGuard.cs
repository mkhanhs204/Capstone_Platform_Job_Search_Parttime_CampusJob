using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Analytics;

public sealed class AnalyticsAccessGuard(ICurrentUser currentUser, IUserAccountRepository users)
{
    public async Task RequireAccessAsync(bool adminOnly = false, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUser.UserId))
            throw new AppException(ErrorCode.AuthenticationRequired);
        var access = await users.GetAccessAsync(currentUser.UserId, cancellationToken);
        var role = access?.Role.Trim().ToUpperInvariant();
        if (access is null)
            throw new AppException(ErrorCode.AnalyticsForbidden);
        if (access.Status != AccountStatus.Active)
            throw new AppException(ErrorCode.AccountBlockedOrInactive);
        if (adminOnly ? role != "ADMIN" : role is not ("ADMIN" or "MANAGER"))
            throw new AppException(ErrorCode.AnalyticsForbidden);
    }
}
