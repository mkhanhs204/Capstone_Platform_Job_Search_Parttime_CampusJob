using CampusJob.Domain.Entities;

namespace CampusJob.Domain.Tests;

public class JobSeekerTests
{
    [Fact]
    public void UpdateSelfIntroduction_ShouldTrimOuterWhitespaceAndPreserveContent()
    {
        var jobSeeker = new JobSeeker();

        jobSeeker.UpdateSelfIntroduction("  First line\r\nSecond line  ");

        Assert.Equal("First line\r\nSecond line", jobSeeker.SelfIntroduction);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \r\n   ")]
    public void UpdateSelfIntroduction_ShouldClearValue_WhenContentIsEmpty(string? content)
    {
        var jobSeeker = new JobSeeker { SelfIntroduction = "Existing introduction" };

        jobSeeker.UpdateSelfIntroduction(content);

        Assert.Null(jobSeeker.SelfIntroduction);
    }
}
