using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Integration.Tests;

public sealed class RecruiterJobQueriesMySqlTests(ApplicationMySqlTestDatabase database)
    : IClassFixture<ApplicationMySqlTestDatabase>
{
    [ApplicationMySqlFact]
    public async Task FiltersByModerationBeforeCountingAndPaging()
    {
        var scenario = await database.SeedAsync();
        await using var context = database.Context();
        var approved = await context.Jobs.SingleAsync(job => job.Id == scenario.JobId);
        approved.CreatedAtUtc = ApplicationMySqlTestDatabase.Now;
        approved.AiModerationStatus = JobAiModerationStatus.Flagged;
        approved.ManagerModerationStatus = JobManagerModerationStatus.Approved;
        var pending = new Job
        {
            RecruiterId = approved.RecruiterId,
            CategoryId = approved.CategoryId,
            Location = approved.Location,
            Title = "Older pending job",
            Salary = 30_000m,
            Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Flagged,
            ManagerModerationStatus = JobManagerModerationStatus.Pending,
            CreatedAtUtc = approved.CreatedAtUtc.AddDays(-1)
        };
        context.Jobs.Add(pending);
        await context.SaveChangesAsync();

        var repository = new JobRepository(context);
        var (items, total) = await repository.GetRecruiterJobsPagedAsync(approved.RecruiterId,
            null, null, null, null, RecruiterJobModerationFilter.Pending, false, 1, 1);
        Assert.Equal(1, total);
        Assert.Equal(pending.Id, Assert.Single(items).Id);

        var (publicJobs, publicCount) = await repository.GetRecruiterJobsPagedAsync(approved.RecruiterId,
            null, JobStatus.Open, null, null, null, true, 1, 1);
        Assert.Equal(1, publicCount);
        Assert.Equal(approved.Id, Assert.Single(publicJobs).Id);
    }

    [ApplicationMySqlFact]
    public async Task ExpiresAfterTheActualLastShiftInVietnamTime()
    {
        var specificScenario = await database.SeedAsync();
        var recurringScenario = await database.SeedAsync();
        await using var context = database.Context();
        var specific = await context.Jobs.Include(job => job.JobTimeSlots)
            .SingleAsync(job => job.Id == specificScenario.JobId);
        var recurring = await context.Jobs.SingleAsync(job => job.Id == recurringScenario.JobId);
        var wednesday = new DateOnly(2026, 11, 18);
        foreach (var shift in specific.JobTimeSlots)
        {
            shift.WorkDate = wednesday;
            shift.StartTime = TimeSpan.FromHours(22);
            shift.EndTime = TimeSpan.FromHours(2);
        }
        recurring.JobType = JobType.RecurringParttime;
        recurring.RecurringShifts.Add(new JobRecurringShift
        {
            ShiftName = "Wednesday night",
            DaysOfWeek = "[3]",
            StartDate = wednesday.AddDays(-2),
            EndDate = wednesday.AddDays(2),
            StartTime = TimeSpan.FromHours(22),
            EndTime = TimeSpan.FromHours(2),
            Vacancies = 1
        });
        await context.SaveChangesAsync();

        var repository = new JobRepository(context);
        var endUtc = new DateTime(2026, 11, 18, 19, 0, 0, DateTimeKind.Utc);
        var before = await repository.GetOverdueOpenJobsAsync(endUtc.AddSeconds(-1));
        Assert.DoesNotContain(before, job => job.Id == specific.Id || job.Id == recurring.Id);
        var atEnd = await repository.GetOverdueOpenJobsAsync(endUtc);
        Assert.Contains(atEnd, job => job.Id == specific.Id);
        Assert.Contains(atEnd, job => job.Id == recurring.Id);
    }
}
