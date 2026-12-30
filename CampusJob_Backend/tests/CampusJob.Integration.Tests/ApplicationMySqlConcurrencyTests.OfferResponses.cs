using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Offers;
using CampusJob.Application.Features.Offers.Commands.RespondToJobOffer;
using CampusJob.Application.Features.Offers.Queries.GetMyJobOfferDetail;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Integration.Tests;

public partial class ApplicationMySqlConcurrencyTests
{
    [ApplicationMySqlFact]
    public async Task OfferResponse_ConfirmConvertsReservedSeatAndAtomicallyResolvesOnlyOwnOverlaps()
    {
        var a = await database.SeedAsync();
        var b = await database.SeedAsync();
        long chosen, pending, offered, adjacent, foreign;
        await using (var seed = database.Context())
        {
            chosen = (await Apply(seed, a).HandleAsync(new(a.FirstShift, AttachCurrentCv: true, AiScreeningConsent: true))).Value;
            pending = (await Apply(seed, a).HandleAsync(new(a.OverlappingShift, AiScreeningConsent: true))).Value;
            adjacent = (await Apply(seed, a).HandleAsync(new(a.AdjacentShift, AiScreeningConsent: true))).Value;
            offered = (await Apply(seed, a).HandleAsync(new(b.FirstShift, AiScreeningConsent: true))).Value;
            foreign = (await Apply(seed, b).HandleAsync(new(a.OverlappingShift, AiScreeningConsent: true))).Value;
            await MakeOfferAsync(seed, chosen);
            await MakeOfferAsync(seed, offered);
        }
        await using var context = database.Context();
        var preview = await OfferPreviewAsync(context, a, chosen);
        var result = (await Respond(context, a).ConfirmAsync(chosen, preview)).Value;
        Assert.Equal(ApplicationStatus.Confirmed, result.Status);
        Assert.False(result.IsReplay);
        Assert.Equal(new[] { pending, offered }.Order(), result.AffectedApplicationIds.Order());
        await using var check = database.Context();
        var selected = (await check.Applications.FindAsync(chosen))!;
        Assert.Equal(a.OriginalCv, selected.CvSnapshotUrl);
        Assert.Equal(ApplicationMySqlTestDatabase.Now, selected.ConfirmedAtUtc);
        Assert.Equal(ApplicationMySqlTestDatabase.Now, selected.RespondedAtUtc);
        Assert.Equal(ApplicationStatus.Withdrawn, (await check.Applications.FindAsync(pending))!.Status);
        Assert.Equal(ApplicationStatus.CancelledConflict, (await check.Applications.FindAsync(offered))!.Status);
        Assert.Equal(ApplicationStatus.Pending, (await check.Applications.FindAsync(adjacent))!.Status);
        Assert.Equal(ApplicationStatus.Pending, (await check.Applications.FindAsync(foreign))!.Status);
        Assert.Equal("CANCELLED_CONFLICT", (await check.ApplicationStatusHistories.Where(item => item.ApplicationId == offered).OrderByDescending(item => item.Id).FirstAsync()).NewStatus);
        await AssertOfferEventsAsync(check, chosen, "OFFER_CONFIRMED");
        await AssertOfferEventsAsync(check, pending, "AUTO_WITHDRAWN_CONFLICT");
        await AssertOfferEventsAsync(check, offered, "AUTO_CANCELLED_CONFLICT");
        await AssertOfferEventsAsync(check, adjacent);
        await AssertOfferEventsAsync(check, foreign);
        Assert.Equal(1, await check.AiScreeningTasks.CountAsync(item => item.ApplicationId == chosen));
        Assert.Equal(1, (await check.JobTimeSlots.FindAsync(a.FirstShift))!.Vacancies);
    }

    [ApplicationMySqlFact]
    public async Task OfferResponse_DeclineChangesOnlySelectedAndRetryDoesNotDuplicateSideEffects()
    {
        var (a, id) = await SeedResponseAsync();
        long other;
        await using (var seed = database.Context()) other = (await Apply(seed, a).HandleAsync(new(a.OverlappingShift, AiScreeningConsent: true))).Value;
        await using var first = database.Context();
        var result = (await Respond(first, a).DeclineAsync(id)).Value;
        Assert.Equal(ApplicationStatus.Declined, result.Status);
        await using var retry = database.Context();
        var replay = (await Respond(retry, a, clock: new OfferClock(ApplicationMySqlTestDatabase.Now.AddDays(3))).DeclineAsync(id)).Value;
        Assert.True(replay.IsReplay);
        Assert.Equal(result.RespondedAtUtc, replay.RespondedAtUtc);
        await AssertOfferEventsAsync(retry, id, "OFFER_DECLINED");
        Assert.Equal(2, await retry.ApplicationStatusHistories.CountAsync(item => item.ApplicationId == id));
        Assert.Equal(ApplicationStatus.Pending, (await retry.Applications.FindAsync(other))!.Status);
    }

    [ApplicationMySqlFact]
    public async Task OfferResponse_ConfirmedRetryAfterDeadlineRemainsIdempotent()
    {
        var (a, id) = await SeedResponseAsync();
        await using (var first = database.Context())
            await Respond(first, a).ConfirmAsync(id, await OfferPreviewAsync(first, a, id));
        await using var retry = database.Context();
        var result = (await Respond(retry, a, clock: new OfferClock(ApplicationMySqlTestDatabase.Now.AddDays(3))).ConfirmAsync(id, null)).Value;
        Assert.True(result.IsReplay);
        Assert.Equal(ApplicationStatus.Confirmed, result.Status);
        await AssertOfferEventsAsync(retry, id, "OFFER_CONFIRMED");
        Assert.Equal(2, await retry.ApplicationStatusHistories.CountAsync(item => item.ApplicationId == id));
    }

    [ApplicationMySqlFact]
    public async Task OfferResponse_ChangedImpactRejectsWithoutAnyMutation()
    {
        var (a, id) = await SeedResponseAsync();
        string version;
        await using (var preview = database.Context()) version = await OfferPreviewAsync(preview, a, id);
        await using (var seed = database.Context()) await Apply(seed, a).HandleAsync(new(a.OverlappingShift, AiScreeningConsent: true));
        await using var context = database.Context();
        Assert.Same(ErrorCode.OfferImpactChanged, (await Assert.ThrowsAsync<AppException>(() => Respond(context, a).ConfirmAsync(id, version))).ErrorCode);
        await AssertUnansweredAsync(a, id);
    }

    [ApplicationMySqlFact]
    public async Task OfferResponse_PostingExpiresWhileConfirmWaitsForJobLock_ConfirmsActiveShiftOffer()
    {
        var (a, id) = await SeedResponseAsync();
        var clock = new PostingClock();
        var cutoff = clock.UtcNow.AddMinutes(1);
        await using var editor = database.Context();
        (await editor.Jobs.FindAsync(a.JobId))!.ExpiredAtUtc = cutoff;
        await editor.SaveChangesAsync();
        var version = await OfferPreviewAsync(editor, a, id);
        using var timeout = Timeout();
        await using var transaction = await editor.Database.BeginTransactionAsync(timeout.Token);
        await editor.Jobs.FromSqlInterpolated($"SELECT * FROM jobs WHERE id = {a.JobId} FOR UPDATE")
            .ToListAsync(timeout.Token);
        await using var candidate = database.Context();
        var confirm = Respond(candidate, a, clock: clock).ConfirmAsync(id, version, timeout.Token);
        try
        {
            await database.WaitForRowLockAsync(candidate, timeout.Token, "jobs");
            clock.UtcNow = cutoff;
        }
        finally { await transaction.RollbackAsync(); }
        var result = (await confirm).Value;
        Assert.Equal(ApplicationStatus.Confirmed, result.Status);
        Assert.Equal(cutoff, result.ConfirmedAtUtc);
        await using var check = database.Context();
        Assert.Equal(ApplicationStatus.Confirmed, (await check.Applications.FindAsync(id))!.Status);
        await AssertOfferEventsAsync(check, id, "OFFER_CONFIRMED");
    }

    private sealed class PostingClock : IClock
    {
        public DateTime UtcNow { get; set; } = ApplicationMySqlTestDatabase.Now;
    }

    [ApplicationMySqlFact]
    public async Task OfferResponse_DeadlineBoundaryRejectsConfirmAndDeclineWithoutWaitingForWorker()
    {
        var (a, id) = await SeedResponseAsync();
        foreach (var confirm in new[] { true, false })
        {
            await using var context = database.Context();
            var handler = Respond(context, a, clock: new OfferClock(ApplicationMySqlTestDatabase.Now.AddHours(12)));
            Assert.Same(ErrorCode.OfferResponseExpired, (await Assert.ThrowsAsync<AppException>(() =>
                confirm ? handler.ConfirmAsync(id, new string('a', 64)) : handler.DeclineAsync(id))).ErrorCode);
        }
        await AssertUnansweredAsync(a, id);
    }

    [ApplicationMySqlFact]
    public async Task OfferResponse_ForeignOrMissingApplicationReturnsNotFound()
    {
        var (a, id) = await SeedResponseAsync();
        var b = await database.SeedAsync();
        foreach (var target in new[] { id, long.MaxValue })
        {
            await using var context = database.Context();
            Assert.Same(ErrorCode.ApplicationNotFound, (await Assert.ThrowsAsync<AppException>(() => Respond(context, b).DeclineAsync(target))).ErrorCode);
        }
        await AssertUnansweredAsync(a, id);
    }

    [ApplicationMySqlFact]
    public async Task OfferResponse_ConfirmedConflictAndMalformedVersionCannotMutate()
    {
        var (a, id) = await SeedResponseAsync();
        await using (var context = database.Context())
            Assert.Same(ErrorCode.OfferImpactVersionRequired, (await Assert.ThrowsAsync<AppException>(() => Respond(context, a).ConfirmAsync(id, "bad"))).ErrorCode);
        await using (var seed = database.Context())
        {
            var other = (await Apply(seed, a).HandleAsync(new(a.OverlappingShift, AiScreeningConsent: true))).Value;
            (await seed.Applications.FindAsync(other))!.MoveToTestStatus(ApplicationStatus.Confirmed);
            await seed.SaveChangesAsync();
        }
        await using var confirm = database.Context();
        var version = await OfferPreviewAsync(confirm, a, id);
        Assert.Same(ErrorCode.ApplicationConfirmedShiftConflict, (await Assert.ThrowsAsync<AppException>(() => Respond(confirm, a).ConfirmAsync(id, version))).ErrorCode);
        await AssertUnansweredAsync(a, id);
    }

    [ApplicationMySqlFact]
    public async Task OfferResponse_FailedFlushRollsBackSelectedConflictsHistoryAndAllOutboxes()
    {
        var (a, id) = await SeedResponseAsync();
        long other;
        await using (var seed = database.Context()) other = (await Apply(seed, a).HandleAsync(new(a.OverlappingShift, AiScreeningConsent: true))).Value;
        await using (var context = database.Context())
        {
            var gate = new GateUnitOfWork(new EfUnitOfWork(context)) { FailAfterFlush = true };
            await Assert.ThrowsAsync<InjectedSaveFailure>(() => ConfirmWithPreviewAsync(context, a, id, gate));
        }
        await AssertUnansweredAsync(a, id);
        await using var retry = database.Context();
        Assert.Equal(ApplicationStatus.Pending, (await retry.Applications.FindAsync(other))!.Status);
        await AssertOfferEventsAsync(retry, other);
        Assert.True((await Respond(retry, a).ConfirmAsync(id, await OfferPreviewAsync(retry, a, id))).IsSuccess);
    }

    [ApplicationMySqlFact]
    public async Task OfferResponse_TwoOverlappingConfirmationsSerializeAndOnlyOneSurvives()
    {
        var (a, id) = await SeedResponseAsync();
        long other;
        await using (var seed = database.Context())
        {
            other = (await Apply(seed, a).HandleAsync(new(a.OverlappingShift, AiScreeningConsent: true))).Value;
            await MakeOfferAsync(seed, other);
        }
        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var v1 = await OfferPreviewAsync(firstContext, a, id);
        var v2 = await OfferPreviewAsync(secondContext, a, other);
        var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext)) { Pause = true };
        using var timeout = Timeout();
        var first = Respond(firstContext, a, gate).ConfirmAsync(id, v1, timeout.Token);
        await WaitFlushedAsync(first, gate, timeout.Token);
        var second = Respond(secondContext, a).ConfirmAsync(other, v2, timeout.Token);
        try { await database.WaitForRowLockAsync(secondContext, timeout.Token); }
        finally { gate.Release.TrySetResult(); await ObserveAsync(first, second); }
        Assert.True((await first).IsSuccess);
        Assert.Same(ErrorCode.ApplicationInvalidStateTransition, (await Assert.ThrowsAsync<AppException>(() => second)).ErrorCode);
        await using var check = database.Context();
        Assert.Equal(ApplicationStatus.CancelledConflict, (await check.Applications.FindAsync(other))!.Status);
        Assert.Equal(1, await check.Applications.CountAsync(item => item.JobSeekerId == a.Owner && item.Status == ApplicationStatus.Confirmed));
    }

    [ApplicationMySqlFact]
    public async Task OfferResponse_TwoReservedSeatsForDifferentOwnersBothConfirmAtZeroAvailability()
    {
        var (a, id) = await SeedResponseAsync();
        var b = await database.SeedAsync();
        long other;
        await using (var seed = database.Context())
        {
            (await seed.JobTimeSlots.FindAsync(a.FirstShift))!.Vacancies = 2;
            await seed.SaveChangesAsync();
            other = (await Apply(seed, b).HandleAsync(new(a.FirstShift, AiScreeningConsent: true))).Value;
            await MakeOfferAsync(seed, other);
        }
        await using var first = database.Context();
        await using var second = database.Context();
        var versions = new[] { await OfferPreviewAsync(first, a, id), await OfferPreviewAsync(second, b, other) };
        var results = await Task.WhenAll(Respond(first, a).ConfirmAsync(id, versions[0]), Respond(second, b).ConfirmAsync(other, versions[1]));
        Assert.All(results, result => Assert.Equal(ApplicationStatus.Confirmed, result.Value.Status));
        await using var check = database.Context();
        Assert.Equal(2, await check.Applications.CountAsync(item => item.JobTimeSlotId == a.FirstShift && item.Status == ApplicationStatus.Confirmed));
    }

    private RespondToJobOfferHandler Respond(CampusJobDbContext context, ApplicationScenario scenario, IUnitOfWork? uow = null, IClock? clock = null)
        => new(new ApplicationRepository(context), new Actor(scenario.Owner), new UserRepository(context), uow ?? new EfUnitOfWork(context),
            clock ?? new Clock(), NullLogger<RespondToJobOfferHandler>.Instance);

    [ApplicationMySqlFact]
    public async Task OfferResponse_AdjacentOffersForSameOwnerCanBothConfirm()
    {
        var (a, id) = await SeedResponseAsync();
        long other;
        await using (var seed = database.Context())
        {
            other = (await Apply(seed, a).HandleAsync(new(a.AdjacentShift, AiScreeningConsent: true))).Value;
            await MakeOfferAsync(seed, other);
        }
        await using var first = database.Context();
        await using var second = database.Context();
        var v1 = await OfferPreviewAsync(first, a, id);
        var v2 = await OfferPreviewAsync(second, a, other);
        var results = await Task.WhenAll(Respond(first, a).ConfirmAsync(id, v1), Respond(second, a).ConfirmAsync(other, v2));
        Assert.All(results, result => Assert.Equal(ApplicationStatus.Confirmed, result.Value.Status));
    }

    [ApplicationMySqlFact]
    public async Task OfferResponse_ConcurrentIdenticalConfirmationsReturnOneReplayWithoutDuplicateEffects()
    {
        var (a, id) = await SeedResponseAsync();
        await using var first = database.Context();
        await using var second = database.Context();
        var version = await OfferPreviewAsync(first, a, id);
        var results = await Task.WhenAll(Respond(first, a).ConfirmAsync(id, version), Respond(second, a).ConfirmAsync(id, version));
        Assert.Single(results.Where(result => result.Value.IsReplay));
        await using var check = database.Context();
        await AssertOfferEventsAsync(check, id, "OFFER_CONFIRMED");
        Assert.Equal(2, await check.ApplicationStatusHistories.CountAsync(item => item.ApplicationId == id));
    }

    [ApplicationMySqlFact]
    public async Task OfferResponse_ConfirmAndDeclineRaceUsesFreshStateInBothWinningOrders()
    {
        foreach (var confirmFirst in new[] { true, false })
        {
            var (a, id) = await SeedResponseAsync();
            await using var firstContext = database.Context();
            await using var secondContext = database.Context();
            var version = await OfferPreviewAsync(firstContext, a, id);
            var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext)) { Pause = true };
            using var timeout = Timeout();
            var firstHandler = Respond(firstContext, a, gate);
            var secondHandler = Respond(secondContext, a);
            var first = confirmFirst ? firstHandler.ConfirmAsync(id, version, timeout.Token) : firstHandler.DeclineAsync(id, timeout.Token);
            await WaitFlushedAsync(first, gate, timeout.Token);
            var second = confirmFirst ? secondHandler.DeclineAsync(id, timeout.Token) : secondHandler.ConfirmAsync(id, version, timeout.Token);
            try { await database.WaitForRowLockAsync(secondContext, timeout.Token); }
            finally { gate.Release.TrySetResult(); await ObserveAsync(first, second); }
            Assert.Equal(confirmFirst ? ApplicationStatus.Confirmed : ApplicationStatus.Declined, (await first).Value.Status);
            Assert.Same(ErrorCode.ApplicationInvalidStateTransition, (await Assert.ThrowsAsync<AppException>(() => second)).ErrorCode);
            await using var check = database.Context();
            await AssertOfferEventsAsync(check, id, confirmFirst ? "OFFER_CONFIRMED" : "OFFER_DECLINED");
        }
    }

    [ApplicationMySqlFact]
    public async Task OfferResponse_InvalidTermsAndOverbookedLegacyReservationRejectConfirmation()
    {
        foreach (var invalidTerms in new[] { true, false })
        {
            var (a, id) = await SeedResponseAsync();
            await using (var seed = database.Context())
            {
                if (invalidTerms) (await seed.Applications.FindAsync(id))!.OfferExpiresAtUtc = null;
                else
                {
                    var b = await database.SeedAsync();
                    var legacy = new CampusJob.Domain.Entities.Application
                    { JobSeekerId = b.Owner, JobId = a.JobId, JobTimeSlotId = a.FirstShift };
                    legacy.MoveToTestStatus(ApplicationStatus.Confirmed);
                    seed.Applications.Add(legacy);
                }
                await seed.SaveChangesAsync();
            }
            await using var context = database.Context();
            var version = await OfferPreviewAsync(context, a, id);
            var error = await Assert.ThrowsAsync<AppException>(() => Respond(context, a).ConfirmAsync(id, version));
            Assert.Same(invalidTerms ? ErrorCode.OfferTermsInvalid : ErrorCode.ShiftVacanciesFull, error.ErrorCode);
            await AssertUnansweredAsync(a, id);
        }
    }
    private async Task<string> OfferPreviewAsync(CampusJobDbContext context, ApplicationScenario a, long id)
        => (await new GetMyJobOfferDetailHandler(new ApplicationRepository(context), new Actor(a.Owner), new UserRepository(context), new Clock())
            .HandleAsync(new(id))).Value.Impact.ImpactVersion;
    private async Task ConfirmWithPreviewAsync(CampusJobDbContext context, ApplicationScenario a, long id, IUnitOfWork uow)
        => await Respond(context, a, uow).ConfirmAsync(id, await OfferPreviewAsync(context, a, id));
    private async Task<(ApplicationScenario Scenario, long Id)> SeedResponseAsync()
    {
        var a = await database.SeedAsync();
        await using var seed = database.Context();
        var id = (await Apply(seed, a).HandleAsync(new(a.FirstShift, AttachCurrentCv: true, AiScreeningConsent: true))).Value;
        await MakeOfferAsync(seed, id);
        return (a, id);
    }
    private static async Task MakeOfferAsync(CampusJobDbContext context, long id)
    {
        var item = (await context.Applications.FindAsync(id))!;
        item.MoveToTestStatus(ApplicationStatus.Offered);
        item.OfferedAtUtc = ApplicationMySqlTestDatabase.Now;
        item.OfferExpiresAtUtc = ApplicationMySqlTestDatabase.Now.AddHours(12);
        await context.SaveChangesAsync();
    }
    // ApplyForShift queues NEW_APPLICATION even when the offer is later seeded directly.
    private static async Task AssertOfferEventsAsync(CampusJobDbContext context, long id, params string[] subsequentEvents)
    {
        // Apply creates the first event. MakeOfferAsync sets the status directly without publishing an offer.
        var events = await context.NotificationOutboxes.Where(row => row.ApplicationId == id)
            .OrderBy(row => row.Id).Select(row => row.EventType).ToListAsync();
        string[] expected = ["NEW_APPLICATION", .. subsequentEvents];
        Assert.Equal(expected, events);
    }

    private async Task AssertUnansweredAsync(ApplicationScenario a, long id)
    {
        await using var check = database.Context();
        var item = (await check.Applications.FindAsync(id))!;
        Assert.Equal(ApplicationStatus.Offered, item.Status);
        Assert.Null(item.RespondedAtUtc);
        Assert.Null(item.ConfirmedAtUtc);
        await AssertOfferEventsAsync(check, id);
        Assert.Equal(1, await check.ApplicationStatusHistories.CountAsync(row => row.ApplicationId == id));
    }
    private sealed class OfferClock(DateTime now) : IClock { public DateTime UtcNow => now; }
}
