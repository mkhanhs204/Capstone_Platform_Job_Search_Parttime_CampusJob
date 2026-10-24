using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Tests;

public class JobSeekerCvTests
{
    [Fact]
    public void SetCurrentCv_ShouldCreateThenUpdateSameEntityWithoutTouchingSnapshotOrVisibility()
    {
        var time = new DateTime(2026, 10, 24, 12, 0, 0, DateTimeKind.Utc);
        var application = new CampusJob.Domain.Entities.Application { CvSnapshotUrl = "historical-file" };
        var profile = new JobSeeker { Id = "owner", ProfileVisibility = ProfileVisibility.Hidden };
        profile.Applications.Add(application);
        var first = profile.SetCurrentCv("first-reference", "first.pdf", time);
        first.Id = 1;
        var replacement = profile.SetCurrentCv("second-reference", "second.pdf", time.AddSeconds(1).AddTicks(1234567));
        Assert.Same(first, replacement);
        Assert.Same(profile, replacement.JobSeeker);
        Assert.Equal("owner", replacement.JobSeekerId);
        Assert.Equal(1, replacement.Id);
        Assert.Equal("second-reference", replacement.FileUrl);
        Assert.Equal("second.pdf", replacement.OriginalFileName);
        Assert.Equal(time.AddSeconds(1), replacement.UploadedAtUtc);
        Assert.Equal(DateTimeKind.Utc, replacement.UploadedAtUtc.Kind);
        Assert.Equal("historical-file", application.CvSnapshotUrl);
        Assert.Equal(ProfileVisibility.Hidden, profile.ProfileVisibility);
        Assert.Null(profile.PublishedAtUtc);
    }

    [Fact]
    public void RemoveCurrentCv_WhenCvExists_ShouldDetachAndReturnCvAndPreserveApplicationsAndVisibility()
    {
        var application = new CampusJob.Domain.Entities.Application { CvSnapshotUrl = "historical-file" };
        var profile = new JobSeeker { Id = "owner", ProfileVisibility = ProfileVisibility.Public };
        profile.Applications.Add(application);
        var cv = profile.SetCurrentCv("reference", "resume.pdf", DateTime.UtcNow);

        var removed = profile.RemoveCurrentCv();

        Assert.Same(cv, removed);
        Assert.Null(profile.JobSeekerCv);
        Assert.Equal("historical-file", application.CvSnapshotUrl);
        Assert.Equal(ProfileVisibility.Public, profile.ProfileVisibility);
    }

    [Fact]
    public void RemoveCurrentCv_WhenCvDoesNotExist_ShouldReturnNull()
    {
        var profile = new JobSeeker { Id = "owner" };
        var removed = profile.RemoveCurrentCv();
        Assert.Null(removed);
        Assert.Null(profile.JobSeekerCv);
    }
}
