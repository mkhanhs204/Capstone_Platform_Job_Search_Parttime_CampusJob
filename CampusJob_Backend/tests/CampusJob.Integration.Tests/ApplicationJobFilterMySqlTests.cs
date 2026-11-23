using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Integration.Tests;

public class ApplicationJobFilterMySqlTests(ApplicationMySqlTestDatabase database) : IClassFixture<ApplicationMySqlTestDatabase>
{
    [ApplicationMySqlFact]
    public async Task FilterCountsAndPaginatesAllOwnedTargetsIncludingWithdrawnOnHiddenJobs()
    {
        var own = await database.SeedAsync();
        var other = await database.SeedAsync();
        long withdrawnId;
        await using (var db = database.Context())
        {
            var job = (await db.Jobs.FindAsync(own.JobId))!;
            job.IsHidden = true;
            var rows = new List<CampusJob.Domain.Entities.Application>();
            for (var i = 0; i < 51; i++)
            {
                var shift = new JobTimeSlot { JobId = own.JobId, WorkDate = new DateOnly(2027, 1, 1).AddDays(i),
                    StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12), Vacancies = 2 };
                var item = new CampusJob.Domain.Entities.Application { JobId = own.JobId, JobSeekerId = own.Owner,
                    JobTimeSlot = shift, AppliedAtUtc = ApplicationMySqlTestDatabase.Now.AddMinutes(i) };
                if (i == 0) item.MoveToTestStatus(ApplicationStatus.Withdrawn);
                db.Applications.Add(item); rows.Add(item);
            }
            db.Applications.Add(new CampusJob.Domain.Entities.Application { JobId = own.JobId, JobSeekerId = other.Owner,
                JobTimeSlotId = own.FirstShift, AppliedAtUtc = ApplicationMySqlTestDatabase.Now.AddDays(1) });
            db.Applications.Add(new CampusJob.Domain.Entities.Application { JobId = other.JobId, JobSeekerId = own.Owner,
                JobTimeSlotId = other.FirstShift, AppliedAtUtc = ApplicationMySqlTestDatabase.Now.AddDays(1) });
            await db.SaveChangesAsync(); withdrawnId = rows[0].Id;
        }
        await using var read = database.Context();
        var repository = new ApplicationRepository(read);
        var (first, total) = await repository.GetMyApplicationsPagedAsync(own.Owner, null, 1, 50, own.JobId);
        var (last, remainingTotal) = await repository.GetMyApplicationsPagedAsync(own.Owner, null, 2, 50, own.JobId);
        Assert.Equal(51, total); Assert.Equal(51, remainingTotal);
        Assert.Equal(50, first.Count);
        Assert.Equal(withdrawnId, Assert.Single(last).Id);
        Assert.Equal(ApplicationStatus.Withdrawn, last[0].Status);
        Assert.All(first.Concat(last), row => { Assert.Equal(own.Owner, row.JobSeekerId); Assert.Equal(own.JobId, row.JobId); });
        Assert.Empty(read.ChangeTracker.Entries());
    }

    [ApplicationMySqlFact]
    public async Task ProjectAndRecurringHistoryRetainNullableTargetIdentifiers()
    {
        foreach (var type in new[] { JobType.ProjectDeadline, JobType.RecurringParttime })
        {
            var own = await database.SeedAsync();
            long? groupId = null;
            await using (var db = database.Context())
            {
                var job = (await db.Jobs.FindAsync(own.JobId))!;
                job.JobType = type; job.Deadline = ApplicationMySqlTestDatabase.Now.AddMonths(1);
                var item = new CampusJob.Domain.Entities.Application { JobId = own.JobId, JobSeekerId = own.Owner,
                    AppliedAtUtc = ApplicationMySqlTestDatabase.Now };
                if (type == JobType.RecurringParttime)
                {
                    var group = new JobRecurringShift { JobId = own.JobId, ShiftName = "History group", DaysOfWeek = "[1,3,5]",
                        StartDate = new(2027, 1, 1), EndDate = new(2027, 2, 1), StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12), Vacancies = 1 };
                    item.JobRecurringShift = group;
                }
                db.Applications.Add(item); await db.SaveChangesAsync(); groupId = item.JobRecurringShiftId;
            }
            await using var read = database.Context();
            var (rows, total) = await new ApplicationRepository(read).GetMyApplicationsPagedAsync(own.Owner, null, 1, 50, own.JobId);
            Assert.Equal(1, total);
            var row = Assert.Single(rows);
            Assert.Null(row.JobTimeSlotId);
            Assert.Equal(groupId, row.JobRecurringShiftId);
        }
    }
}
