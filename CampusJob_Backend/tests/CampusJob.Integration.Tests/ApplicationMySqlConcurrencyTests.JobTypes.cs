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
    [InlineData(JobType.SpecificShift, "decline", ApplicationStatus.Declined)]
    [InlineData(JobType.SpecificShift, "expire", ApplicationStatus.OfferExpired)]
    [InlineData(JobType.RecurringParttime, "withdraw", ApplicationStatus.Withdrawn)]
    [InlineData(JobType.RecurringParttime, "decline", ApplicationStatus.Declined)]
    [InlineData(JobType.RecurringParttime, "expire", ApplicationStatus.OfferExpired)]
    [InlineData(JobType.ProjectDeadline, "withdraw", ApplicationStatus.Withdrawn)]
    [InlineData(JobType.ProjectDeadline, "decline", ApplicationStatus.Declined)]
    [InlineData(JobType.ProjectDeadline, "expire", ApplicationStatus.OfferExpired)]
    public async Task SeekerOutcome_WithdrawDeclineAndExpireAreAtomic(JobType type,string flow,ApplicationStatus status)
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
        await using(var context=database.Context()) id=(await Apply(context,a).HandleAsync(new(type==JobType.SpecificShift?a.FirstShift:null,"Cover",true,a.JobId,recurringId, AiScreeningConsent: true))).Value;
        await using(var context=database.Context())
        {
            if(flow=="withdraw") await Withdraw(context,a).HandleAsync(new(id));
            else {
                await SeedSeekerOfferAsync(context, id);
                if(flow=="decline") await Respond(context,a).DeclineAsync(id);
                else Assert.True((await ExpireOffer(context,clock:new OfferClock(ApplicationMySqlTestDatabase.Now.AddHours(12))).HandleAsync(new(id,a.Owner))).Value);
            }
        }
        await using var check=database.Context();
        var stored=(await check.Applications.FindAsync(id))!;
        Assert.Equal(status,stored.Status);Assert.Equal(a.OriginalCv,stored.CvSnapshotUrl);
        Assert.Equal(flow=="withdraw"?2:3,await check.ApplicationStatusHistories.CountAsync(h=>h.ApplicationId==id));
        if (flow == "expire")
            await AssertOfferEventsAsync(check, id, "APPLICATION_OFFER_EXPIRED", "APPLICATION_OFFER_EXPIRED");
        else
            await AssertOfferEventsAsync(check, id, flow == "withdraw" ? "APPLICATION_WITHDRAWN" : "OFFER_DECLINED");
    }

    [ApplicationMySqlTheory]
    [InlineData(JobType.SpecificShift)]
    [InlineData(JobType.RecurringParttime)]
    [InlineData(JobType.ProjectDeadline)]
    public async Task SeekerJourney_ApplyReadConfirmAndReplayPreserveSnapshot(JobType type)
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
                "Cover", true, a.JobId, recurringId, AiScreeningConsent: true))).Value;
        await using (var sending = database.Context())
            await SeedSeekerOfferAsync(sending, id);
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
        await AssertOfferEventsAsync(check, id, "OFFER_CONFIRMED");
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
        var firstSnapshot = await new ApplicationRepository(firstContext).GetSeekerOfferMutationSnapshotAsync(a.Owner, firstId, timeout.Token);
        var selected = Assert.Single(firstSnapshot.Applications);
        Assert.Equal(1, firstSnapshot.Capacity(selected, ApplicationMySqlTestDatabase.Now).Available);
        await secondUow.BeginReadCommittedTransactionAsync(timeout.Token);
        var waiting = new ApplicationRepository(secondContext).GetSeekerOfferMutationSnapshotAsync(b.Owner, secondId, timeout.Token);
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
            selectedId = (await Apply(seed, scenario).HandleAsync(new(scenario.FirstShift, AiScreeningConsent: true))).Value;
            var oldJob = (await seed.Jobs.FindAsync(scenario.JobId))!;
            var recurringJob = new Job
            {
                Title = "Recurring target", JobType = JobType.RecurringParttime,
                Salary = 30_000m,
                RecruiterId = oldJob.RecruiterId, CategoryId = oldJob.CategoryId, Location = oldJob.Location.Copy() as NetTopologySuite.Geometries.Point ?? oldJob.Location
            };
            var projectJob = new Job
            {
                Title = "Project target", JobType = JobType.ProjectDeadline, Vacancies = 3,
                Salary = 500_000m,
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
        var snapshot = await new ApplicationRepository(context).GetSeekerOfferMutationSnapshotAsync(scenario.Owner, selectedId);
        Assert.Equal(3, snapshot.Applications.Count);
        var recurring = Assert.Single(snapshot.Applications, a => a.Id == recurringApplicationId);
        var project = Assert.Single(snapshot.Applications, a => a.Id == projectApplicationId);
        Assert.Null(recurring.JobTimeSlot);
        Assert.NotNull(recurring.JobRecurringShift);
        Assert.Null(project.JobTimeSlot);
        Assert.Null(project.JobRecurringShift);
        Assert.Equal((1, 1, 1), snapshot.Capacity(recurring, ApplicationMySqlTestDatabase.Now));
        Assert.Equal((1, 1, 1), snapshot.Capacity(project, ApplicationMySqlTestDatabase.Now));
        Assert.Empty(OfferImpactCalculator.Calculate(project, snapshot.Applications, ApplicationMySqlTestDatabase.Now).AffectedApplications);
        Assert.True(OfferDeadlinePolicy.Evaluate(project, ApplicationMySqlTestDatabase.Now).CanRespond);
        await uow.RollbackTransactionAsync();
        // Recruiter integration is a handoff dependency; this suite verifies the seeker entrypoint only.
        var rows = await new ApplicationRepository(context).GetSeekerApplicationsAsync(scenario.Owner);
        Assert.Equal(3, rows.Count);
    }

    // Consumer fixture: a valid offer contract, not a call to the recruiter's send handler.
    private static async Task SeedSeekerOfferAsync(CampusJob.Infrastructure.Persistence.CampusJobDbContext context, long id)
    {
        var item = await context.Applications.Include(a => a.Job).Include(a => a.JobTimeSlot)
            .Include(a => a.JobRecurringShift).SingleAsync(a => a.Id == id);
        item.MoveToTestStatus(ApplicationStatus.Offered);
        item.OfferedAtUtc = ApplicationMySqlTestDatabase.Now;
        item.OfferExpiresAtUtc = OfferDeadlinePolicy.GetMaximumDeadlineUtc(item, ApplicationMySqlTestDatabase.Now);
        item.StatusReason = "RECRUITER_SENT_OFFER";
        context.ApplicationStatusHistories.Add(new ApplicationStatusHistory { ApplicationId = id,
            OldStatus = "PENDING", NewStatus = "OFFERED", CreatedAtUtc = ApplicationMySqlTestDatabase.Now });
        await context.SaveChangesAsync();
    }

    [ApplicationMySqlFact]
    public async Task SeekerApplyRejectsShiftBelongingToAnotherJob()
    {
        var first = await database.SeedAsync();
        var other = await database.SeedAsync();
        await using var context = database.Context();
        var error = await Assert.ThrowsAsync<CampusJob.Application.Common.Exceptions.AppException>(() =>
            Apply(context, first).HandleAsync(new(first.FirstShift, JobId: other.JobId, AiScreeningConsent: true)));
        Assert.Same(CampusJob.Application.Common.Exceptions.ErrorCode.ApplicationTargetInvalid, error.ErrorCode);
        Assert.Empty(await context.Applications.Where(a => a.JobSeekerId == first.Owner).ToArrayAsync());
    }

    [ApplicationMySqlFact]
    public async Task SeekerApplyRefreshesPreviouslyTrackedCapacity()
    {
        var source = await database.SeedAsync();
        var other = await database.SeedAsync();
        await using (var seed = database.Context())
        {
            (await seed.JobTimeSlots.FindAsync(source.FirstShift))!.Vacancies = 2;
            await seed.SaveChangesAsync();
        }
        await using var applying = database.Context();
        await new ShiftRepository(applying).GetByIdAsync(source.FirstShift);
        await using (var editor = database.Context())
        {
            (await editor.JobTimeSlots.FindAsync(source.FirstShift))!.Vacancies = 1;
            var reservation = new JobApplication { JobId = source.JobId, JobTimeSlotId = source.FirstShift, JobSeekerId = other.Owner };
            reservation.MoveToTestStatus(ApplicationStatus.Confirmed);
            editor.Applications.Add(reservation);
            await editor.SaveChangesAsync();
        }
        var error = await Assert.ThrowsAsync<CampusJob.Application.Common.Exceptions.AppException>(() =>
            Apply(applying, source).HandleAsync(new(source.FirstShift, AiScreeningConsent: true)));
        Assert.Same(CampusJob.Application.Common.Exceptions.ErrorCode.ShiftVacanciesFull, error.ErrorCode);
        Assert.Empty(await applying.Applications.Where(a => a.JobSeekerId == source.Owner).ToArrayAsync());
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
                "Cover", true, a.JobId, recurringId, AiScreeningConsent: true))).Value;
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
        await AssertOfferEventsAsync(check, id, "APPLICATION_OFFERED", "OFFER_CONFIRMED");
    }


    [ApplicationMySqlFact]
    public async Task ModerationReadsActualRecurringMetadataAndPendingNotificationIsIdempotent()
    {
        var data = await database.SeedAsync();
        await using (var seed = database.Context())
        {
            var job = (await seed.Jobs.FindAsync(data.JobId))!;
            job.JobType = JobType.RecurringParttime; job.IsRemote = true;
            job.AiModerationStatus = JobAiModerationStatus.Flagged;
            job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
            seed.JobRecurringShifts.Add(new(){JobId=job.Id,ShiftName="Review group",DaysOfWeek="[1,3,5]",StartDate=new(2026,11,16),EndDate=new(2026,12,16),StartTime=TimeSpan.FromHours(8),EndTime=TimeSpan.FromHours(12),Vacancies=2});
            await seed.SaveChangesAsync();
        }
        await using (var read = database.Context())
        {
            var rows = await new ModerationRepository(read).GetPendingJobsAsync(null,50,new());
            var row = Assert.Single(rows.Where(j=>j.Id==data.JobId));
            Assert.Equal(JobType.RecurringParttime,row.JobType); Assert.True(row.IsRemote);
            Assert.Equal("[1,3,5]",Assert.Single(row.RecurringShifts).DaysOfWeek);
        }
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddScoped<CampusJob.Infrastructure.Persistence.CampusJobDbContext>(services,_=>database.Context());
        await using var provider = Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(services);
        var scopes = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Microsoft.Extensions.DependencyInjection.IServiceScopeFactory>(provider);
        var notifications = new ModerationNotificationService(scopes,Microsoft.Extensions.Logging.Abstractions.NullLogger<ModerationNotificationService>.Instance);
        string recruiter;
        await using(var read=database.Context())recruiter=await read.Jobs.Where(j=>j.Id==data.JobId).Select(j=>j.RecruiterId).SingleAsync();
        await notifications.NotifyRecruiterJobPendingReviewAsync(recruiter,data.JobId,"Review group");
        await notifications.NotifyRecruiterJobPendingReviewAsync(recruiter,data.JobId,"Review group");
        await using var check=database.Context();
        Assert.Equal(0,await check.Notifications.CountAsync(n=>n.UserId==recruiter && n.SourceEventType=="JOB_PENDING_RECRUITER"));
    }
}
