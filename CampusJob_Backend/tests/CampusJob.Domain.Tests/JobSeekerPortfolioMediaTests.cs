using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Tests;

public class JobSeekerPortfolioMediaTests
{
    [Fact]
    public void AddPortfolioMedia_ShouldNormalizeExistingOrderAndAppendMedia()
    {
        var jobSeeker = CreateJobSeeker(
            Media(2, 9),
            Media(1, 4));

        var added = jobSeeker.AddPortfolioMedia(
            PortfolioMediaType.Image,
            "https://cdn.example/new.jpg",
            "  Project image  ");

        Assert.Equal("jobseeker-1", added.JobSeekerId);
        Assert.Same(jobSeeker, added.JobSeeker);
        Assert.Equal(2, added.DisplayOrder);
        Assert.Equal("Project image", added.Caption);
        Assert.Equal(new[] { 0, 1, 2 }, jobSeeker.JobSeekerPortfolioMedia
            .OrderBy(media => media.DisplayOrder)
            .Select(media => media.DisplayOrder));
    }

    [Fact]
    public void ReorderPortfolioMedia_ShouldAssignContiguousDisplayOrder()
    {
        var jobSeeker = CreateJobSeeker(Media(1, 0), Media(2, 1), Media(3, 2));

        jobSeeker.ReorderPortfolioMedia([3, 1, 2]);

        Assert.Equal(new long[] { 3, 1, 2 }, jobSeeker.JobSeekerPortfolioMedia
            .OrderBy(media => media.DisplayOrder)
            .Select(media => media.Id));
        Assert.Equal(new[] { 0, 1, 2 }, jobSeeker.JobSeekerPortfolioMedia
            .OrderBy(media => media.DisplayOrder)
            .Select(media => media.DisplayOrder));
    }

    [Fact]
    public void ReorderPortfolioMedia_ShouldRejectIdsThatDoNotExactlyMatchCollection()
    {
        var jobSeeker = CreateJobSeeker(Media(1, 0), Media(2, 1));

        Assert.Throws<ArgumentException>(() => jobSeeker.ReorderPortfolioMedia([1, 1]));
        Assert.Throws<ArgumentException>(() => jobSeeker.ReorderPortfolioMedia([1]));
        Assert.Throws<ArgumentException>(() => jobSeeker.ReorderPortfolioMedia([1, 99]));
    }

    [Fact]
    public void RemovePortfolioMedia_ShouldReturnRemovedMediaAndNormalizeRemainingOrder()
    {
        var jobSeeker = CreateJobSeeker(Media(1, 7), Media(2, 2), Media(3, 5));

        var removed = jobSeeker.RemovePortfolioMedia(3);

        Assert.NotNull(removed);
        Assert.Equal(3, removed.Id);
        Assert.Equal(new long[] { 2, 1 }, jobSeeker.JobSeekerPortfolioMedia
            .OrderBy(media => media.DisplayOrder)
            .Select(media => media.Id));
        Assert.Equal(new[] { 0, 1 }, jobSeeker.JobSeekerPortfolioMedia
            .OrderBy(media => media.DisplayOrder)
            .Select(media => media.DisplayOrder));
        Assert.Null(jobSeeker.RemovePortfolioMedia(99));
    }

    [Theory]
    [InlineData("  Caption  ", "Caption")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void UpdateCaption_ShouldTrimOrClearCaption(string? input, string? expected)
    {
        var media = new JobSeekerPortfolioMedia { Caption = "Old" };

        media.UpdateCaption(input);

        Assert.Equal(expected, media.Caption);
    }

    private static JobSeeker CreateJobSeeker(params JobSeekerPortfolioMedia[] media) =>
        new()
        {
            Id = "jobseeker-1",
            JobSeekerPortfolioMedia = media.ToList()
        };

    private static JobSeekerPortfolioMedia Media(long id, int displayOrder) =>
        new()
        {
            Id = id,
            JobSeekerId = "jobseeker-1",
            MediaType = PortfolioMediaType.Image,
            MediaUrl = $"https://cdn.example/{id}.jpg",
            DisplayOrder = displayOrder
        };
}
