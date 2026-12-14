using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public sealed class WarningCountTests
{
    private static readonly DateTime Start = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void LatestWarningStartsANew72HourWindow()
    {
        var user = new User();
        user.RecordWarning(Start);
        user.RecordWarning(Start.AddDays(2));
        user.ApplyWarningDecay(Start.AddDays(5).AddTicks(-1));
        Assert.Equal(2, user.WarningCount);
        user.ApplyWarningDecay(Start.AddDays(5));
        user.ApplyWarningDecay(Start.AddDays(5));
        Assert.Equal(1, user.WarningCount);
        Assert.Equal(Start.AddDays(8), user.NextWarningDecayAtUtc);
        user.ApplyWarningDecay(Start.AddDays(8));
        Assert.Equal(0, user.WarningCount);
        Assert.Null(user.NextWarningDecayAtUtc);
    }

    [Fact]
    public void OverdueWarningsExpireBeforeCheckingWhetherToBlock()
    {
        var user = new User { AccountStatus = AccountStatus.Active, WarningCount = 3 };
        user.RecordWarning(Start);
        Assert.False(user.RecordWarning(Start.AddDays(7)));
        Assert.Equal(3, user.WarningCount);
        Assert.Equal(Start.AddDays(10), user.NextWarningDecayAtUtc);
        Assert.Equal(AccountStatus.Active, user.AccountStatus);
    }

    [Fact]
    public void UnblockingClearsBothWarningsAndPendingDecay()
    {
        var user = new User { AccountStatus = AccountStatus.Active, WarningCount = 4 };
        user.RecordWarning(Start);
        user.ChangeAccountStatus(AccountStatus.Active, Start.AddDays(1));
        Assert.Equal(0, user.WarningCount);
        Assert.Null(user.NextWarningDecayAtUtc);
    }

    [Fact]
    public void DecayCatchesUpAfterDowntimeAndNeverUnlocksABlockedUser()
    {
        var user = new User { AccountStatus = AccountStatus.Active, WarningCount = 4 };
        Assert.True(user.RecordWarning(Start));
        user.ApplyWarningDecay(Start.AddDays(7));
        Assert.Equal(3, user.WarningCount);
        Assert.Equal(Start.AddDays(9), user.NextWarningDecayAtUtc);
        user.ApplyWarningDecay(Start.AddDays(40));
        Assert.Equal(0, user.WarningCount);
        Assert.Null(user.NextWarningDecayAtUtc);
        Assert.Equal(AccountStatus.Blocked, user.AccountStatus);
    }
}
