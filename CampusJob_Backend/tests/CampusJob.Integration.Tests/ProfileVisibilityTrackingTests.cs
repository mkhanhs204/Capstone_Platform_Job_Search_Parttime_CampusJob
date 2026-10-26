using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Integration.Tests;

public class ProfileVisibilityTrackingTests
{
    [Theory]
    [InlineData(ProfileVisibility.Hidden, ProfileVisibility.Public)]
    [InlineData(ProfileVisibility.Public, ProfileVisibility.Hidden)]
    [InlineData(ProfileVisibility.Public, ProfileVisibility.Public)]
    [InlineData(ProfileVisibility.Hidden, ProfileVisibility.Hidden)]
    public void Transition_ShouldTrackOnlyChangedVisibilityColumns(ProfileVisibility initial, ProfileVisibility requested)
    {
        using var context = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=localhost;Database=unused;User=root;",
                new MySqlServerVersion(new Version(8, 0, 21)), options => options.UseNetTopologySuite()).Options);
        var previous = new DateTime(2026, 10, 23, 10, 0, 0, DateTimeKind.Utc);
        var owner = new JobSeeker { Id = "owner", ProfileVisibility = initial, PublishedAtUtc = previous };
        context.Attach(owner);

        owner.SetProfileVisibility(requested, previous.AddDays(1));
        context.ChangeTracker.DetectChanges();

        var modified = context.Entry(owner).Properties.Where(property => property.IsModified)
            .Select(property => property.Metadata.Name).Order().ToArray();
        var expected = initial == requested ? Array.Empty<string>()
            : requested == ProfileVisibility.Public ? new[] { "ProfileVisibility", "PublishedAtUtc" }
            : new[] { "ProfileVisibility" };
        Assert.Equal(expected, modified);
        Assert.Equal(initial == requested ? EntityState.Unchanged : EntityState.Modified, context.Entry(owner).State);
        Assert.Single(context.ChangeTracker.Entries());
    }
}
