using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Tests;

public class JobSeekerProfileVisibilityTests
{
    [Theory]
    [InlineData(ProfileVisibility.Hidden, ProfileVisibility.Public, false)]
    [InlineData(ProfileVisibility.Hidden, ProfileVisibility.Public, true)]
    [InlineData(ProfileVisibility.Public, ProfileVisibility.Hidden, false)]
    [InlineData(ProfileVisibility.Public, ProfileVisibility.Hidden, true)]
    [InlineData(ProfileVisibility.Public, ProfileVisibility.Public, false)]
    [InlineData(ProfileVisibility.Public, ProfileVisibility.Public, true)]
    [InlineData(ProfileVisibility.Hidden, ProfileVisibility.Hidden, false)]
    [InlineData(ProfileVisibility.Hidden, ProfileVisibility.Hidden, true)]
    public void SetProfileVisibility_ShouldApplyOnlyRealTransitions(
        ProfileVisibility initial, ProfileVisibility requested, bool previouslyPublished)
    {
        var now = new DateTime(2026, 10, 24, 10, 0, 0, DateTimeKind.Utc);
        DateTime? previousTime = previouslyPublished ? now.AddDays(-1) : null;
        var owner = new JobSeeker { ProfileVisibility = initial, PublishedAtUtc = previousTime };

        var changed = owner.SetProfileVisibility(requested, now);

        Assert.Equal(initial != requested, changed);
        Assert.Equal(requested, owner.ProfileVisibility);
        Assert.Equal(initial != requested && requested == ProfileVisibility.Public ? now : previousTime, owner.PublishedAtUtc);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void SetProfileVisibility_ShouldRejectUndefinedValuesWithoutChangingState(int value)
    {
        var owner = new JobSeeker();
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.SetProfileVisibility((ProfileVisibility)value, DateTime.UtcNow));
        Assert.Equal(ProfileVisibility.Hidden, owner.ProfileVisibility);
        Assert.Null(owner.PublishedAtUtc);
    }

    [Fact]
    public void SetProfileVisibility_ShouldRefreshPublicationTimeOnlyAfterHidingAndRepublishing()
    {
        var owner = new JobSeeker();
        var first = new DateTime(2026, 10, 24, 10, 0, 0, DateTimeKind.Utc);

        Assert.True(owner.SetProfileVisibility(ProfileVisibility.Public, first));
        Assert.False(owner.SetProfileVisibility(ProfileVisibility.Public, first.AddHours(1)));
        Assert.Equal(first, owner.PublishedAtUtc);
        Assert.True(owner.SetProfileVisibility(ProfileVisibility.Hidden, first.AddHours(2)));
        Assert.Equal(first, owner.PublishedAtUtc);
        Assert.True(owner.SetProfileVisibility(ProfileVisibility.Public, first.AddHours(3)));
        Assert.Equal(first.AddHours(3), owner.PublishedAtUtc);
    }
}
