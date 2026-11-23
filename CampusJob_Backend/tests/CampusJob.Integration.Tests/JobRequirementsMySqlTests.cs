using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Integration.Tests;

public sealed class JobRequirementsMySqlTests(ApplicationMySqlTestDatabase database)
    : IClassFixture<ApplicationMySqlTestDatabase>
{
    [ApplicationMySqlFact]
    public async Task JobDetailsAndProfileSkillsWorkAfterDroppingJobRequiredSkills()
    {
        var scenario = await database.SeedAsync();
        const string requirements = "Biết sử dụng máy POS.";

        await using (var context = database.Context())
        {
            var job = await context.Jobs.SingleAsync(job => job.Id == scenario.JobId);
            job.Requirements = requirements;
            context.JobSeekerSkills.Add(new JobSeekerSkill
            {
                JobSeekerId = scenario.Owner,
                Skill = new Skill { Name = "POS" },
                ProficiencyLevel = ProficiencyLevel.Beginner
            });
            await context.SaveChangesAsync();
        }

        await using var readContext = database.Context();
        var jobs = new JobRepository(readContext);
        var publicDetail = Assert.IsType<Job>(await jobs.GetJobDetailAsync(scenario.JobId));
        var recruiterDetail = Assert.IsType<Job>(await jobs.GetWithDetailsByIdAsync(scenario.JobId));
        Assert.Equal(requirements, publicDetail.Requirements);
        Assert.Equal(requirements, recruiterDetail.Requirements);
        Assert.Single(recruiterDetail.JobCandidateCriteria);

        var profileSkills = new JobSeekerSkillRepository(readContext);
        var profile = Assert.IsType<JobSeeker>(await profileSkills.GetForUpdateAsync(scenario.Owner));
        Assert.Equal(ProficiencyLevel.Beginner, Assert.Single(profile.JobSeekerSkills).ProficiencyLevel);
    }
}
