using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.SendJobOffer;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public partial class ApplicationMySqlConcurrencyTests
{
    [ApplicationMySqlFact]
    public async Task OfferCapacity_TwoRecruiterRequestsForLastSeat_OnlyOneReservationCommits()
    {
        var a = await database.SeedAsync();
        var b = await database.SeedAsync();
        long firstId, secondId;
        await using (var seed = database.Context())
        {
            firstId = (await Apply(seed, a).HandleAsync(new(a.FirstShift))).Value;
            secondId = (await Apply(seed, b).HandleAsync(new(a.FirstShift))).Value;
        }
        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext)) { Pause = true };
        using var timeout = Timeout();
        var first = SendOffer(firstContext, a, gate).HandleAsync(new(a.JobId, firstId), timeout.Token);
        await WaitFlushedAsync(first, gate, timeout.Token);
        var second = SendOffer(secondContext, a).HandleAsync(new(a.JobId, secondId), timeout.Token);
        try
        {
            await database.WaitForRowLockAsync(secondContext, timeout.Token, "job_time_slots");
            Assert.False(second.IsCompleted);
        }
        finally { gate.Release.TrySetResult(); await ObserveAsync(first, second); }
        Assert.True((await first).IsSuccess);
        Assert.Same(ErrorCode.ShiftVacanciesFull, (await Assert.ThrowsAsync<AppException>(() => second)).ErrorCode);
        await using var check = database.Context();
        Assert.Equal(1, await check.Applications.CountAsync(item => item.JobTimeSlotId == a.FirstShift && item.Status == ApplicationStatus.Offered));
        Assert.Equal(ApplicationStatus.Pending, (await check.Applications.FindAsync(secondId))!.Status);
        Assert.False(await check.NotificationOutboxes.AnyAsync(item => item.ApplicationId == secondId));
    }

    [ApplicationMySqlFact]
    public async Task OfferCapacity_VacancyEditWaitsForReservationThenRejectsStaleReduction()
    {
        var a = await database.SeedAsync();
        var b = await database.SeedAsync();
        long id;
        await using (var seed = database.Context())
        {
            (await seed.JobTimeSlots.FindAsync(a.FirstShift))!.Vacancies = 2;
            var reservation = new JobApplication { JobSeekerId = b.Owner, JobId = a.JobId, JobTimeSlotId = a.FirstShift };
            reservation.MoveToTestStatus(ApplicationStatus.Confirmed);
            seed.Applications.Add(reservation);
            await seed.SaveChangesAsync();
            id = (await Apply(seed, a).HandleAsync(new(a.FirstShift))).Value;
        }
        await using var sending = database.Context();
        await using var editing = database.Context();
        var job = (await new JobRepository(editing).GetByIdAsync(a.JobId))!;
        job.JobTimeSlots.Single(item => item.Id == a.FirstShift).Vacancies = 1;
        var gate = new GateUnitOfWork(new EfUnitOfWork(sending)) { Pause = true };
        using var timeout = Timeout();
        var send = SendOffer(sending, a, gate).HandleAsync(new(a.JobId, id), timeout.Token);
        await WaitFlushedAsync(send, gate, timeout.Token);
        var uow = new EfUnitOfWork(editing);
        await uow.BeginReadCommittedTransactionAsync(timeout.Token);
        var validation = new JobRepository(editing).ValidateShiftChangesForUpdateAsync(job, ApplicationMySqlTestDatabase.Now, timeout.Token);
        try { await database.WaitForRowLockAsync(editing, timeout.Token, "job_time_slots"); }
        finally { gate.Release.TrySetResult(); await ObserveAsync(send, validation); }
        Assert.True((await send).IsSuccess);
        Assert.Same(ErrorCode.ShiftVacanciesBelowReservedCount, (await Assert.ThrowsAsync<AppException>(() => validation)).ErrorCode);
        await uow.RollbackTransactionAsync(timeout.Token);
    }

    [ApplicationMySqlFact]
    public async Task OfferCapacity_FailedFlushRollsBackReservationHistoryAndOutbox()
    {
        var a = await database.SeedAsync();
        long id;
        await using (var seed = database.Context()) id = (await Apply(seed, a).HandleAsync(new(a.FirstShift))).Value;
        await using (var send = database.Context())
        {
            var gate = new GateUnitOfWork(new EfUnitOfWork(send)) { FailAfterFlush = true };
            await Assert.ThrowsAsync<InjectedSaveFailure>(() => SendOffer(send, a, gate).HandleAsync(new(a.JobId, id)));
        }
        await using var check = database.Context();
        Assert.Equal(ApplicationStatus.Pending, (await check.Applications.FindAsync(id))!.Status);
        Assert.Equal(1, await check.ApplicationStatusHistories.CountAsync(item => item.ApplicationId == id));
        Assert.False(await check.NotificationOutboxes.AnyAsync(item => item.ApplicationId == id));
        Assert.True((await SendOffer(check, a).HandleAsync(new(a.JobId, id))).IsSuccess);
    }

    private SendJobOfferHandler SendOffer(CampusJobDbContext context, ApplicationScenario scenario, IUnitOfWork? uow = null)
    {
        var recruiter = context.Jobs.AsNoTracking().Where(item => item.Id == scenario.JobId).Select(item => item.RecruiterId).Single();
        return new(new Actor(recruiter), new JobRepository(context), new ApplicationRepository(context), uow ?? new EfUnitOfWork(context), new Clock());
    }
}
