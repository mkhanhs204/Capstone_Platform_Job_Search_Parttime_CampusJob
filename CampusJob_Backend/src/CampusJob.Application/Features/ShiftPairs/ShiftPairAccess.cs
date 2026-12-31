using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.ShiftPairs;

internal static class ShiftPairAccess
{
    public static async Task<string> RequireSeekerAsync(ICurrentUser currentUser, IUserRepository users,
        CancellationToken cancellationToken)
    {
        var owner = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(owner))
            throw new AppException(ErrorCode.AuthenticationRequired);
        var user = await users.GetByIdWithRoleAsync(owner, cancellationToken);
        if (user is null || user.AccountStatus != AccountStatus.Active)
            throw new AppException(ErrorCode.AccountBlockedOrInactive);
        return owner;
    }
}
