using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Tests;

public class JobSeekerSkillsTests
{
    [Fact]
    public void SetSkill_ShouldAssignOwner_AndUpdateSameEntityWithoutDuplicate()
    {
        var owner = new JobSeeker { Id = "owner" };
        var skill = new Skill { Id = 1, Name = "Teamwork" };
        owner.SetSkill(skill, ProficiencyLevel.Beginner);
        var selection = Assert.Single(owner.JobSeekerSkills);

        owner.SetSkill(skill, ProficiencyLevel.Advanced);
        Assert.Same(selection, Assert.Single(owner.JobSeekerSkills));
        Assert.Same(owner, selection.JobSeeker);
        Assert.Equal("owner", selection.JobSeekerId);
        Assert.Same(skill, selection.Skill);
        Assert.Equal(ProficiencyLevel.Advanced, selection.ProficiencyLevel);

        owner.SetSkill(skill, null);
        Assert.Null(selection.ProficiencyLevel);
    }

    [Fact]
    public void RemoveSkill_ShouldRemoveOnlyMatchingAssignment()
    {
        var owner = new JobSeeker { Id = "owner" };
        owner.SetSkill(new Skill { Id = 1 }, null);
        owner.SetSkill(new Skill { Id = 2 }, null);

        Assert.Equal(1, owner.RemoveSkill(1)!.SkillId);
        Assert.Equal(2, Assert.Single(owner.JobSeekerSkills).SkillId);
        Assert.Null(owner.RemoveSkill(1));
    }

    [Fact]
    public void SetSkill_ShouldRejectNullSkill()
    {
        var owner = new JobSeeker();
        Assert.Throws<ArgumentNullException>(() => owner.SetSkill(null!, null));
        Assert.Empty(owner.JobSeekerSkills);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(-1, null)]
    [InlineData(1, -1)]
    [InlineData(1, 3)]
    public void SetSkill_ShouldRejectInvalidIdOrLevel(long id, int? level)
    {
        var owner = new JobSeeker();
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.SetSkill(new Skill { Id = id }, (ProficiencyLevel?)level));
        Assert.Empty(owner.JobSeekerSkills);
    }
}
