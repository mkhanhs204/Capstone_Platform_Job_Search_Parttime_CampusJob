using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Integration.Tests;

public class JobSeekerSkillTrackingTests
{
    [Fact]
    public void Replacement_ShouldTrackInsertUpdateDelete_WithoutInsertingCatalogueOrReplacingRetainedKey()
    {
        using var context = CreateContext();
        var owner = new JobSeeker { Id = "owner" };
        var catalogue = new[] {
            new Skill { Id = 1, Name = "Old" }, new Skill { Id = 2, Name = "Retained" },
            new Skill { Id = 3, Name = "Added" } };
        owner.SetSkill(catalogue[0], ProficiencyLevel.Beginner);
        owner.SetSkill(catalogue[1], ProficiencyLevel.Intermediate);
        context.Attach(owner);
        context.Attach(catalogue[2]);
        var retained = owner.JobSeekerSkills.Single(skill => skill.SkillId == 2);
        var repository = new JobSeekerSkillRepository(context);

        var removed = owner.RemoveSkill(1)!;
        repository.Remove(removed);
        owner.SetSkill(catalogue[1], ProficiencyLevel.Advanced);
        owner.SetSkill(catalogue[2], null);
        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Deleted, context.Entry(removed).State);
        Assert.Equal(EntityState.Modified, context.Entry(retained).State);
        Assert.Equal(EntityState.Added, context.Entry(owner.JobSeekerSkills.Single(skill => skill.SkillId == 3)).State);
        Assert.All(catalogue, skill => Assert.Equal(EntityState.Unchanged, context.Entry(skill).State));
        Assert.Equal(EntityState.Unchanged, context.Entry(owner).State);
        Assert.Equal(3, context.ChangeTracker.Entries<JobSeekerSkill>().Count());
    }

    [Fact]
    public async Task EmptyIdLookup_ShouldReturnEmptyWithoutDatabaseAccess()
    {
        using var context = CreateContext();
        var repository = new JobSeekerSkillRepository(context);

        Assert.Empty(await repository.GetByIdsAsync([]));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    private static CampusJobDbContext CreateContext() => new(new DbContextOptionsBuilder<CampusJobDbContext>()
        .UseMySql("Server=localhost;Database=unused;User=root;",
            new MySqlServerVersion(new Version(8, 0, 21)), options => options.UseNetTopologySuite())
        .Options);
}
