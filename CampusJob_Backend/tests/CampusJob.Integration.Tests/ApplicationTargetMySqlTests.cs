using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MySqlConnector;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

// The fixture creates/migrates/drops its own random database; the supplied database is never used.
public sealed class ApplicationTargetMySqlTests(ApplicationMySqlTestDatabase database) : IClassFixture<ApplicationMySqlTestDatabase>
{
    [ApplicationMySqlFact]
    public async Task UpgradeRejectsDuplicateLegacyProjectsBeforeChangingApplicationSchema()
    {
        var scenario = await database.SeedAsync();
        await using var context = database.Context();
        var job = await context.Jobs.FindAsync(scenario.JobId);
        job!.JobType = JobType.ProjectDeadline;
        await context.SaveChangesAsync();
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync("20261112025337_DropJobRequiredSkills");
        try
        {
            await context.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO applications (jobseeker_id, job_id) VALUES ({scenario.Owner}, {scenario.JobId}), ({scenario.Owner}, {scenario.JobId})");
            var error = await Assert.ThrowsAsync<MySqlException>(() => migrator.MigrateAsync());
            Assert.Equal(1062, error.Number);
            Assert.Contains("repair_invalid_or_duplicate_application_targets", error.Message);
            var count = await context.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS Value FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name = 'applications' AND column_name = 'project_job_id'")
                .SingleAsync();
            Assert.Equal(0, count);
            var applications = await context.Database.SqlQuery<long>($"SELECT COUNT(*) AS Value FROM applications WHERE job_id = {scenario.JobId}").SingleAsync();
            Assert.Equal(2, applications);
        }
        finally
        {
            // Only this fixture's generated DB: make the intentionally poisoned fixture usable again.
            await context.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM applications WHERE job_id = {scenario.JobId}");
            await migrator.MigrateAsync();
        }
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [ApplicationMySqlFact]
    public async Task ProjectUniquenessIncludesWithdrawnHistoryButAllowsAnotherOwner()
    {
        var scenario = await database.SeedAsync();
        var otherOwner = await database.SeedAsync();
        await using (var context = database.Context())
        {
            var job = await context.Jobs.FindAsync(scenario.JobId);
            job!.JobType = JobType.ProjectDeadline;
            var original = new JobApplication { JobSeekerId = scenario.Owner, JobId = scenario.JobId };
            original.ChangeStatus(ApplicationStatus.Withdrawn);
            context.Applications.Add(original);
            context.Applications.Add(new JobApplication { JobSeekerId = otherOwner.Owner, JobId = scenario.JobId });
            await context.SaveChangesAsync();
        }
        await using var duplicate = database.Context();
        duplicate.Applications.Add(new JobApplication { JobSeekerId = scenario.Owner, JobId = scenario.JobId });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => duplicate.SaveChangesAsync());
        Assert.Equal(1062, Assert.IsType<MySqlException>(error.InnerException).Number);
        Assert.Contains("uq_app_jobseeker_project", error.InnerException!.Message);
    }

    [ApplicationMySqlFact]
    public async Task RecurringTargetsAreUniquePerGroupAndCannotReferenceAnotherJobOrBothKinds()
    {
        var scenario = await database.SeedAsync();
        var otherJob = await database.SeedAsync();
        long firstId;
        long secondId;
        await using (var context = database.Context())
        {
            var job = await context.Jobs.FindAsync(scenario.JobId);
            job!.JobType = JobType.RecurringParttime;
            var first = Group(scenario.JobId, "Morning");
            var second = Group(scenario.JobId, "Afternoon");
            context.JobRecurringShifts.AddRange(first, second);
            await context.SaveChangesAsync();
            firstId = first.Id;
            secondId = second.Id;
            context.Applications.AddRange(
                new JobApplication { JobSeekerId = scenario.Owner, JobId = scenario.JobId, JobRecurringShiftId = firstId },
                new JobApplication { JobSeekerId = scenario.Owner, JobId = scenario.JobId, JobRecurringShiftId = secondId });
            await context.SaveChangesAsync();
        }
        await using (var duplicate = database.Context())
        {
            duplicate.Applications.Add(new JobApplication { JobSeekerId = scenario.Owner, JobId = scenario.JobId, JobRecurringShiftId = firstId });
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => duplicate.SaveChangesAsync());
            Assert.Equal(1062, Assert.IsType<MySqlException>(error.InnerException).Number);
        }
        await using (var mismatch = database.Context())
        {
            mismatch.Applications.Add(new JobApplication { JobSeekerId = otherJob.Owner, JobId = otherJob.JobId, JobRecurringShiftId = firstId });
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => mismatch.SaveChangesAsync());
            Assert.Equal(1452, Assert.IsType<MySqlException>(error.InnerException).Number);
        }
        await using (var conflicting = database.Context())
        {
            conflicting.Applications.Add(new JobApplication { JobSeekerId = otherJob.Owner, JobId = scenario.JobId,
                JobRecurringShiftId = firstId, JobTimeSlotId = scenario.FirstShift });
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => conflicting.SaveChangesAsync());
            Assert.Equal(3819, Assert.IsType<MySqlException>(error.InnerException).Number);
        }
        await using var deletion = database.Context();
        deletion.JobRecurringShifts.Remove((await deletion.JobRecurringShifts.FindAsync(firstId))!);
        var deleteError = await Assert.ThrowsAsync<DbUpdateException>(() => deletion.SaveChangesAsync());
        Assert.Equal(1451, Assert.IsType<MySqlException>(deleteError.InnerException).Number);
    }

    private static JobRecurringShift Group(long jobId, string name) => new()
    {
        JobId = jobId, ShiftName = name, DaysOfWeek = "[1,3,5]", StartDate = new(2026, 12, 1),
        EndDate = new(2026, 12, 31), StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12), Vacancies = 2
    };
}
