using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;

namespace CampusJob.Domain.Tests;

public class ApplicationTargetRulesTests
{
    [Theory]
    [InlineData(JobType.SpecificShift, 12L, null)]
    [InlineData(JobType.RecurringParttime, null, 34L)]
    [InlineData(JobType.ProjectDeadline, null, null)]
    public void AllowsExactlyTheIdentityRequiredByTheJobType(JobType type, long? shift, long? recurring)
        => Assert.True(ApplicationTargetRules.IsValid(type, 9, shift, recurring));

    [Theory]
    [InlineData(JobType.SpecificShift, null, null)]
    [InlineData(JobType.SpecificShift, null, 34L)]
    [InlineData(JobType.RecurringParttime, null, null)]
    [InlineData(JobType.RecurringParttime, 12L, null)]
    [InlineData(JobType.ProjectDeadline, 12L, null)]
    [InlineData(JobType.ProjectDeadline, null, 34L)]
    [InlineData(JobType.SpecificShift, 12L, 34L)]
    [InlineData(JobType.RecurringParttime, 12L, 34L)]
    [InlineData(JobType.ProjectDeadline, 12L, 34L)]
    [InlineData(JobType.SpecificShift, 0L, null)]
    [InlineData(JobType.RecurringParttime, null, -1L)]
    [InlineData((JobType)0, 12L, null)]
    public void RejectsMissingConflictingOrInvalidTargetIds(JobType type, long? shift, long? recurring)
        => Assert.False(ApplicationTargetRules.IsValid(type, 9, shift, recurring));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RequiresAPersistedJobId(long jobId)
        => Assert.False(ApplicationTargetRules.IsValid(JobType.ProjectDeadline, jobId, null, null));
}
