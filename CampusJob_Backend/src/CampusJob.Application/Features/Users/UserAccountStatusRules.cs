using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Users;

public static class UserAccountStatusRules
{
    // Verification only changes the active/pending state; restrictions take precedence.
    public static AccountStatus EffectiveStatus(AccountStatus status, DateTime? emailVerifiedAtUtc) =>
        status == AccountStatus.Active && emailVerifiedAtUtc == null
            ? AccountStatus.PendingVerification
            : status;

    public static bool CanTransition(AccountStatus current, AccountStatus target, DateTime? emailVerifiedAtUtc)
    {
        if (!Enum.IsDefined(current) || !Enum.IsDefined(target)) return false;
        current = EffectiveStatus(current, emailVerifiedAtUtc);
        if (target == current) return false;
        return target switch
        {
            AccountStatus.Active => emailVerifiedAtUtc != null,
            AccountStatus.PendingVerification => emailVerifiedAtUtc == null &&
                current is AccountStatus.Suspended or AccountStatus.Blocked or AccountStatus.Deactivated,
            AccountStatus.Suspended or AccountStatus.Blocked or AccountStatus.Deactivated => true,
            _ => false
        };
    }
}
