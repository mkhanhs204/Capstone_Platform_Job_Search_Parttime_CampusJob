using CampusJob.Application.Features.Users;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class UserAccountStatusRulesTests
{
    [Theory]
    [InlineData(AccountStatus.PendingVerification, false, "Suspended,Blocked,Deactivated")]
    [InlineData(AccountStatus.PendingVerification, true, "Active,Suspended,Blocked,Deactivated")]
    [InlineData(AccountStatus.Active, false, "Suspended,Blocked,Deactivated")]
    [InlineData(AccountStatus.Active, true, "Suspended,Blocked,Deactivated")]
    [InlineData(AccountStatus.Suspended, false, "PendingVerification,Blocked,Deactivated")]
    [InlineData(AccountStatus.Suspended, true, "Active,Blocked,Deactivated")]
    [InlineData(AccountStatus.Blocked, false, "PendingVerification,Suspended,Deactivated")]
    [InlineData(AccountStatus.Blocked, true, "Active,Suspended,Deactivated")]
    [InlineData(AccountStatus.Deactivated, false, "PendingVerification,Suspended,Blocked")]
    [InlineData(AccountStatus.Deactivated, true, "Active,Suspended,Blocked")]
    public void Transitions_RequireVerificationAndExcludeTheCurrentState(AccountStatus current, bool verified, string expected)
    {
        DateTime? verifiedAt = verified ? DateTime.UtcNow : null;
        var allowed = Enum.GetValues<AccountStatus>()
            .Where(target => UserAccountStatusRules.CanTransition(current, target, verifiedAt))
            .Select(target => target.ToString());

        Assert.Equal(expected.Split(','), allowed);
        Assert.False(UserAccountStatusRules.CanTransition(current, (AccountStatus)100, verifiedAt));
    }
}
