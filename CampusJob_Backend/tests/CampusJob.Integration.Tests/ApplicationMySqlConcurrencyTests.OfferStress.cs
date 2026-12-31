using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Integration.Tests;

public partial class ApplicationMySqlConcurrencyTests
{
    [ApplicationMySqlFact]
    public async Task OfferStress_TwelveRecruiterRequestsRespectFourSeatsAndAllReservationsCanConfirm()
    {
        var job = await database.SeedAsync();
        var applicants = new List<(ApplicationScenario Owner, long Id)>();
        await using (var seed = database.Context())
        {
            (await seed.JobTimeSlots.FindAsync(job.FirstShift))!.Vacancies = 4;
            await seed.SaveChangesAsync();
        }
        for (var i = 0; i < 12; i++)
        {
            var owner = i == 0 ? job : await database.SeedAsync();
            await using var seed = database.Context();
            applicants.Add((owner, (await Apply(seed, owner).HandleAsync(new(job.FirstShift, AiScreeningConsent: true))).Value));
        }
        var results = await Task.WhenAll(applicants.Select(async candidate =>
        {
            await using var context = database.Context();
            try { await SendOffer(context, job).HandleAsync(new(job.JobId, candidate.Id)); return (candidate.Owner, candidate.Id, Sent: true); }
            catch (AppException error) when (error.ErrorCode == ErrorCode.ShiftVacanciesFull)
            { return (candidate.Owner, candidate.Id, Sent: false); }
        }));
        var offered = results.Where(item => item.Sent).ToArray();
        Assert.Equal(4, offered.Length);
        await Task.WhenAll(offered.Select(async candidate =>
        {
            await using var context = database.Context();
            var version = await OfferPreviewAsync(context, candidate.Owner, candidate.Id);
            Assert.True((await Respond(context, candidate.Owner).ConfirmAsync(candidate.Id, version)).IsSuccess);
        }));
        await using var check = database.Context();
        Assert.Equal(4, await check.Applications.CountAsync(item => item.JobTimeSlotId == job.FirstShift && item.Status == ApplicationStatus.Confirmed));
        Assert.Equal(8, await check.Applications.CountAsync(item => item.JobTimeSlotId == job.FirstShift && item.Status == ApplicationStatus.Pending));
        foreach (var candidate in results)
        {
            if (candidate.Sent)
                await AssertOfferEventsAsync(check, candidate.Id, "APPLICATION_OFFERED", "OFFER_CONFIRMED");
            else
                await AssertOfferEventsAsync(check, candidate.Id);
        }
    }

    [ApplicationMySqlFact]
    public async Task OfferStress_ConfirmationWinsAgainstNewOverlappingApplicationWithoutCreatingAnotherPending()
    {
        var (a, id) = await SeedResponseAsync();
        await using var confirmContext = database.Context();
        await using var applyContext = database.Context();
        var version = await OfferPreviewAsync(confirmContext, a, id);
        var gate = new GateUnitOfWork(new EfUnitOfWork(confirmContext)) { Pause = true };
        using var timeout = Timeout();
        var confirm = Respond(confirmContext, a, gate).ConfirmAsync(id, version, timeout.Token);
        await WaitFlushedAsync(confirm, gate, timeout.Token);
        var apply = Apply(applyContext, a).HandleAsync(new(a.OverlappingShift, AiScreeningConsent: true), timeout.Token);
        try { await database.WaitForRowLockAsync(applyContext, timeout.Token); }
        finally { gate.Release.TrySetResult(); await ObserveAsync(confirm, apply); }
        Assert.True((await confirm).IsSuccess);
        Assert.Same(ErrorCode.ApplicationConfirmedShiftConflict, (await Assert.ThrowsAsync<AppException>(() => apply)).ErrorCode);
        await using var check = database.Context();
        Assert.Equal(1, await check.Applications.CountAsync(item => item.JobSeekerId == a.Owner));
    }

    [ApplicationMySqlFact]
    public async Task OfferStress_NewOverlappingApplicationWinsAndRequiresUpdatedConfirmationPreview()
    {
        var (a, id) = await SeedResponseAsync();
        await using var applyContext = database.Context();
        await using var confirmContext = database.Context();
        var version = await OfferPreviewAsync(confirmContext, a, id);
        var gate = new GateUnitOfWork(new EfUnitOfWork(applyContext)) { Pause = true };
        using var timeout = Timeout();
        var apply = Apply(applyContext, a, gate).HandleAsync(new(a.OverlappingShift, AiScreeningConsent: true), timeout.Token);
        await WaitFlushedAsync(apply, gate, timeout.Token);
        var confirm = Respond(confirmContext, a).ConfirmAsync(id, version, timeout.Token);
        try { await database.WaitForRowLockAsync(confirmContext, timeout.Token); }
        finally { gate.Release.TrySetResult(); await ObserveAsync(apply, confirm); }
        Assert.True((await apply).IsSuccess);
        Assert.Same(ErrorCode.OfferImpactChanged, (await Assert.ThrowsAsync<AppException>(() => confirm)).ErrorCode);
        await AssertUnansweredAsync(a, id);
        await using var check = database.Context();
        Assert.Equal(ApplicationStatus.Pending, (await check.Applications.FindAsync((await apply).Value))!.Status);
    }
}
