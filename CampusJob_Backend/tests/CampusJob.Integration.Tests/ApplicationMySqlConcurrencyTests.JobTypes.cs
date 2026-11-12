using CampusJob.Application.Features.Offers;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public partial class ApplicationMySqlConcurrencyTests
{
    [ApplicationMySqlTheory]
    [InlineData(JobType.SpecificShift, "withdraw", ApplicationStatus.Withdrawn)]
    [InlineData(JobType.SpecificShift, "reject", ApplicationStatus.Rejected)]
    [InlineData(JobType.SpecificShift, "decline", ApplicationStatus.Declined)]
    [InlineData(JobType.SpecificShift, "expire", ApplicationStatus.OfferExpired)]
    [InlineData(JobType.RecurringParttime, "withdraw", ApplicationStatus.Withdrawn)]
    [InlineData(JobType.RecurringParttime, "reject", ApplicationStatus.Rejected)]
    [InlineData(JobType.RecurringParttime, "decline", ApplicationStatus.Declined)]
    [InlineData(JobType.RecurringParttime, "expire", ApplicationStatus.OfferExpired)]
    [InlineData(JobType.ProjectDeadline, "withdraw", ApplicationStatus.Withdrawn)]
    [InlineData(JobType.ProjectDeadline, "reject", ApplicationStatus.Rejected)]
    [InlineData(JobType.ProjectDeadline, "decline", ApplicationStatus.Declined)]
    [InlineData(JobType.ProjectDeadline, "expire", ApplicationStatus.OfferExpired)]
    public async Task ThreeTypeOutcome_WithdrawRejectDeclineAndExpireAreAtomic(JobType type,string flow,ApplicationStatus status)
    {
        var a = await database.SeedAsync();
        long? recurringId = null;
        await using (var seed = database.Context())
        {
            var job = (await seed.Jobs.FindAsync(a.JobId))!;
            job.JobType = type; job.Deadline = ApplicationMySqlTestDatabase.Now.AddDays(10);
            if (type == JobType.RecurringParttime)
            {
                var group = new JobRecurringShift { JobId = job.Id, ShiftName = "Morning", DaysOfWeek = "[3,5]",
                    StartDate = new(2026,11,3), EndDate = new(2026,11,10), StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12), Vacancies = 1 };
                seed.JobRecurringShifts.Add(group); await seed.SaveChangesAsync(); recurringId = group.Id;
            }
            await seed.SaveChangesAsync();
        }
        long id;
        await using(var context=database.Context()) id=(await Apply(context,a).HandleAsync(new(type==JobType.SpecificShift?a.FirstShift:null,"Cover",true,a.JobId,recurringId))).Value;
        await using(var context=database.Context())
        {
            if(flow=="withdraw") await Withdraw(context,a).HandleAsync(new(id));
            else if(flow=="reject") {
                var recruiter=await context.Jobs.Where(j=>j.Id==a.JobId).Select(j=>j.RecruiterId).SingleAsync();
                await new CampusJob.Application.Features.Jobs.Commands.RejectCandidate.RejectCandidateHandler(new Actor(recruiter),new JobRepository(context),new ApplicationRepository(context),new EfUnitOfWork(context)).HandleAsync(new(Reason: "Not suitable", JobId: a.JobId, ApplicationId: id));
            }
            else {
                await SendOffer(context,a).HandleAsync(new(a.JobId,id));
                if(flow=="decline") await Respond(context,a).DeclineAsync(id);
                else Assert.True((await ExpireOffer(context,clock:new OfferClock(ApplicationMySqlTestDatabase.Now.AddHours(12))).HandleAsync(new(id,a.Owner))).Value);
            }
        }
        await using var check=database.Context();
        var stored=(await check.Applications.FindAsync(id))!;
        Assert.Equal(status,stored.Status);Assert.Equal(a.OriginalCv,stored.CvSnapshotUrl);
        Assert.Equal(flow=="withdraw"||flow=="reject"?2:3,await check.ApplicationStatusHistories.CountAsync(h=>h.ApplicationId==id));
        Assert.Equal(flow=="withdraw"||flow=="reject"?1:3,await check.NotificationOutboxes.CountAsync(n=>n.ApplicationId==id));
    }

    [ApplicationMySqlTheory]
    [InlineData(JobType.SpecificShift)]
    [InlineData(JobType.RecurringParttime)]
    [InlineData(JobType.ProjectDeadline)]
    public async Task ThreeTypeJourney_ApplySendReadConfirmAndReplayPreserveSnapshot(JobType type)
    {
        var a = await database.SeedAsync();
        long? recurringId = null;
        await using (var seed = database.Context())
        {
            var job = (await seed.Jobs.FindAsync(a.JobId))!;
            job.JobType = type; job.Deadline = ApplicationMySqlTestDatabase.Now.AddDays(10);
            if (type == JobType.RecurringParttime)
            {
                var group = new JobRecurringShift { JobId = job.Id, ShiftName = "Morning", DaysOfWeek = "[3,5]",
                    StartDate = new(2026,11,3), EndDate = new(2026,11,10), StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12), Vacancies = 1 };
                seed.JobRecurringShifts.Add(group); await seed.SaveChangesAsync(); recurringId = group.Id;
            }
            await seed.SaveChangesAsync();
        }
        long id;
        await using (var submitting = database.Context())
            id = (await Apply(submitting,a).HandleAsync(new(type == JobType.SpecificShift ? a.FirstShift : null,
                "Cover", true, a.JobId, recurringId))).Value;
        await using (var sending = database.Context())
            Assert.True((await SendOffer(sending,a).HandleAsync(new(a.JobId,id))).IsSuccess);
        await using (var responding = database.Context())
        {
            var repo = new ApplicationRepository(responding);
            var detail = (await new CampusJob.Application.Features.Offers.Queries.GetMyJobOfferDetail.GetMyJobOfferDetailHandler(
                repo,new Actor(a.Owner),new UserRepository(responding),new Clock()).HandleAsync(new(id))).Value;
            Assert.Equal(type,detail.JobType); Assert.True(detail.CanConfirm);
            Assert.Equal(recurringId,detail.JobRecurringShiftId);
            Assert.True((await Respond(responding,a).ConfirmAsync(id,detail.Impact.ImpactVersion)).IsSuccess);
            Assert.True((await Respond(responding,a).ConfirmAsync(id,detail.Impact.ImpactVersion)).Value.IsReplay);
        }
        await using var check = database.Context();
        var stored = (await check.Applications.FindAsync(id))!;
        Assert.Equal(ApplicationStatus.Confirmed,stored.Status);
        Assert.Equal(a.OriginalCv,stored.CvSnapshotUrl);
        Assert.Equal(3,await check.ApplicationStatusHistories.CountAsync(h=>h.ApplicationId==id));
        Assert.Equal(3,await check.NotificationOutboxes.CountAsync(n=>n.ApplicationId==id));
    }

    [ApplicationMySqlTheory]
    [InlineData(JobType.RecurringParttime)]
    [InlineData(JobType.ProjectDeadline)]
    public async Task MixedTargets_ParentLockSerializesLastSeatAcrossDifferentSeekers(JobType type)
    {
        var a = await database.SeedAsync();
        var b = await database.SeedAsync();
        long firstId, secondId;
        await using (var seed = database.Context())
        {
            var job = (await seed.Jobs.FindAsync(a.JobId))!;
            job.JobType = type;
            job.Vacancies = 1;
            job.Deadline = ApplicationMySqlTestDatabase.Now.AddDays(10);
            JobRecurringShift? group = null;
            if (type == JobType.RecurringParttime)
            {
                group = new JobRecurringShift { Job = job, ShiftName = "Last seat", DaysOfWeek = "[3,5]",
                    StartDate = new(2026, 11, 3), EndDate = new(2026, 11, 10),
                    StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12), Vacancies = 1 };
                seed.JobRecurringShifts.Add(group);
            }
            await seed.SaveChangesAsync();
            var first = new JobApplication { JobId = job.Id, JobSeekerId = a.Owner, JobRecurringShiftId = group?.Id };
            var second = new JobApplication { JobId = job.Id, JobSeekerId = b.Owner, JobRecurringShiftId = group?.Id };
            seed.Applications.AddRange(first, second);
            await seed.SaveChangesAsync();
            firstId = first.Id;
            secondId = second.Id;
        }
        using var timeout = Timeout();
        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var firstUow = new EfUnitOfWork(firstContext);
        var secondUow = new EfUnitOfWork(secondContext);
        await firstUow.BeginReadCommittedTransactionAsync(timeout.Token);
        var firstSnapshot = await new ApplicationRepository(firstContext).GetOfferMutationSnapshotAsync(a.Owner, firstId, timeout.Token);
        var selected = Assert.Single(firstSnapshot.Applications);
        Assert.Equal(1, firstSnapshot.Capacity(selected, ApplicationMySqlTestDatabase.Now).Available);
        await secondUow.BeginReadCommittedTransactionAsync(timeout.Token);
        var waiting = new ApplicationRepository(secondContext).GetOfferMutationSnapshotAsync(b.Owner, secondId, timeout.Token);
        try
        {
            await database.WaitForRowLockAsync(secondContext, timeout.Token, "jobs");
            Assert.False(waiting.IsCompleted);
            selected.ChangeStatus(ApplicationStatus.Offered);
            selected.OfferedAtUtc = ApplicationMySqlTestDatabase.Now;
            selected.OfferExpiresAtUtc = ApplicationMySqlTestDatabase.Now.AddHours(1);
            await firstUow.CommitTransactionAsync(timeout.Token);
        }
        finally
        {
            // Release a failed assertion's locks too, so the test cannot strand another transaction.
            if (firstContext.Database.CurrentTransaction is not null) await firstUow.RollbackTransactionAsync();
        }
        var secondSnapshot = await waiting;
        Assert.Equal(0, secondSnapshot.Capacity(Assert.Single(secondSnapshot.Applications), ApplicationMySqlTestDatabase.Now).Available);
        await secondUow.RollbackTransactionAsync(timeout.Token);
    }

    [ApplicationMySqlFact]
    public async Task MixedTargets_SnapshotLoadsNullableSchedulesAndCountsEachCapacityPool()
    {
        var scenario = await database.SeedAsync();
        var other = await database.SeedAsync();
        long selectedId, recurringApplicationId, projectApplicationId;
        await using (var seed = database.Context())
        {
            selectedId = (await Apply(seed, scenario).HandleAsync(new(scenario.FirstShift))).Value;
            var oldJob = (await seed.Jobs.FindAsync(scenario.JobId))!;
            var recurringJob = new Job
            {
                Title = "Recurring target", JobType = JobType.RecurringParttime,
                RecruiterId = oldJob.RecruiterId, CategoryId = oldJob.CategoryId, Location = oldJob.Location.Copy() as NetTopologySuite.Geometries.Point ?? oldJob.Location
            };
            var projectJob = new Job
            {
                Title = "Project target", JobType = JobType.ProjectDeadline, Vacancies = 3,
                Deadline = ApplicationMySqlTestDatabase.Now.AddDays(10),
                RecruiterId = oldJob.RecruiterId, CategoryId = oldJob.CategoryId, Location = oldJob.Location.Copy() as NetTopologySuite.Geometries.Point ?? oldJob.Location
            };
            var group = new JobRecurringShift
            {
                Job = recurringJob, ShiftName = "Morning", DaysOfWeek = "[3,5]", Vacancies = 3,
                StartDate = new(2026, 11, 3), EndDate = new(2026, 11, 10),
                StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(12)
            };
            seed.Jobs.AddRange(recurringJob, projectJob);
            seed.JobRecurringShifts.Add(group);
            await seed.SaveChangesAsync();
            JobApplication Reservation(string owner, Job job, JobRecurringShift? recurring, ApplicationStatus status)
            {
                var item = new JobApplication { JobSeekerId = owner, JobId = job.Id, JobRecurringShiftId = recurring?.Id,
                    OfferedAtUtc = ApplicationMySqlTestDatabase.Now.AddHours(-1),
                    OfferExpiresAtUtc = ApplicationMySqlTestDatabase.Now.AddHours(1) };
                item.MoveToTestStatus(status);
                return item;
            }
            var ownRecurring = Reservation(scenario.Owner, recurringJob, group, ApplicationStatus.Offered);
            var ownProject = Reservation(scenario.Owner, projectJob, null, ApplicationStatus.Offered);
            seed.Applications.AddRange(ownRecurring, ownProject,
                Reservation(other.Owner, recurringJob, group, ApplicationStatus.Confirmed),
                Reservation(other.Owner, projectJob, null, ApplicationStatus.Completed));
            await seed.SaveChangesAsync();
            recurringApplicationId = ownRecurring.Id;
            projectApplicationId = ownProject.Id;
        }
        await using var context = database.Context();
        var uow = new EfUnitOfWork(context);
        await uow.BeginReadCommittedTransactionAsync();
        var snapshot = await new ApplicationRepository(context).GetOfferMutationSnapshotAsync(scenario.Owner, selectedId);
        Assert.Equal(3, snapshot.Applications.Count);
        var recurring = Assert.Single(snapshot.Applications, a => a.Id == recurringApplicationId);
        var project = Assert.Single(snapshot.Applications, a => a.Id == projectApplicationId);
        Assert.Null(recurring.JobTimeSlot);
        Assert.NotNull(recurring.JobRecurringShift);
        Assert.Null(project.JobTimeSlot);
        Assert.Null(project.JobRecurringShift);
        Assert.Equal((1, 1, 1), snapshot.Capacity(recurring, ApplicationMySqlTestDatabase.Now));
        Assert.Equal((1, 1, 1), snapshot.Capacity(project, ApplicationMySqlTestDatabase.Now));
        Assert.Empty(OfferImpactCalculator.Calculate(project, snapshot.Applications).AffectedApplications);
        Assert.True(OfferDeadlinePolicy.Evaluate(project, ApplicationMySqlTestDatabase.Now).CanRespond);
        await uow.RollbackTransactionAsync();
        // Existing specific-shift writers must keep working with mixed active applications.
        Assert.True((await SendOffer(context, scenario).HandleAsync(new(scenario.JobId, selectedId))).IsSuccess);
    }
}
