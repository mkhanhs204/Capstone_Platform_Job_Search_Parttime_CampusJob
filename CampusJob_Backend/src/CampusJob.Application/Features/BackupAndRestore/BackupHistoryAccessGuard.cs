using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.BackupAndRestore;

public sealed class BackupHistoryAccessGuard(
    ICurrentUser currentUser,
    IUserAccountRepository users)
{
    public async Task RequireAdminAsync(
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var account = await users.GetAccessAsync(userId, cancellationToken);
        if (account is null)
        {
            await Task.Delay(150, cancellationToken);
            account = await users.GetAccessAsync(userId, cancellationToken);
        }

        if (account is null)
            throw new ForbiddenException("Bạn không có quyền xem lịch sử backup và restore.");

        if (account.Status != AccountStatus.Active)
            throw new AppException(ErrorCode.AccountBlockedOrInactive);

        if (!string.Equals(account.Role.Trim(), "ADMIN", StringComparison.OrdinalIgnoreCase))
            throw new ForbiddenException("Chỉ quản trị viên được xem lịch sử backup và restore.");
    }
}
