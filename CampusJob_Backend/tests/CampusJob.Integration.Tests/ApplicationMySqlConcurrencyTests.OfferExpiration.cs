using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Offers.Commands.ExpireJobOffer;
using CampusJob.Application.Features.Offers.Queries.GetOfferExpirationCandidates;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MySqlConnector;

namespace CampusJob.Integration.Tests;

public partial class ApplicationMySqlConcurrencyTests
{
    [ApplicationMySqlFact]
    public async Task OfferExpiry_ConcurrentWorkersCommitExactlyOneSystemOutcomeAndPreserveOtherApplications()
    {
        var (a, id) = await SeedExpiredOfferAsync();
        long other;
        await using (var seed = database.Context()) other = (await Apply(seed, a).HandleAsync(new(a.OverlappingShift, AiScreeningConsent: true))).Value;
        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext)) { Pause = true };
        using var timeout = Timeout();
        var first = ExpireOffer(firstContext, gate).HandleAsync(new(id, a.Owner), timeout.Token);
        await WaitFlushedAsync(first, gate, timeout.Token);
        var second = ExpireOffer(secondContext).HandleAsync(new(id, a.Owner), timeout.Token);
        try { await database.WaitForRowLockAsync(secondContext, timeout.Token); }
        finally { gate.Release.TrySetResult(); await ObserveAsync(first, second); }
        Assert.True((await first).Value);
        Assert.False((await second).Value);
        await AssertExpiredOfferAsync(a, id);
        await using var check = database.Context();
        Assert.Equal(ApplicationStatus.Pending, (await check.Applications.FindAsync(other))!.Status);
        Assert.Equal(1, await check.ApplicationStatusHistories.CountAsync(item => item.ApplicationId == other));
    }

    [ApplicationMySqlFact]
    public async Task OfferExpiry_WinningWorkerPreventsLateConfirmAndDeclineInBothCases()
    {
        foreach (var confirm in new[] { true, false })
        {
            var (a, id) = await SeedExpiredOfferAsync();
            await using var workerContext = database.Context();
            await using var apiContext = database.Context();
            var version = await OfferPreviewAsync(apiContext, a, id);
            var gate = new GateUnitOfWork(new EfUnitOfWork(workerContext)) { Pause = true };
            using var timeout = Timeout();
            var worker = ExpireOffer(workerContext, gate).HandleAsync(new(id, a.Owner), timeout.Token);
            await WaitFlushedAsync(worker, gate, timeout.Token);
            var response = confirm ? Respond(apiContext, a).ConfirmAsync(id, version, timeout.Token) : Respond(apiContext, a).DeclineAsync(id, timeout.Token);
            try { await database.WaitForRowLockAsync(apiContext, timeout.Token); }
            finally { gate.Release.TrySetResult(); await ObserveAsync(worker, response); }
            Assert.True((await worker).Value);
            Assert.Same(ErrorCode.ApplicationInvalidStateTransition, (await Assert.ThrowsAsync<AppException>(() => response)).ErrorCode);
            await AssertExpiredOfferAsync(a, id);
        }
    }

    [ApplicationMySqlFact]
    public async Task OfferExpiry_EarlierConfirmOrDeclineWinsAndWorkerDoesNotOverwriteAfterDeadline()
    {
        foreach (var confirm in new[] { true, false })
        {
            var (a, id) = await SeedResponseAsync();
            var deadline = ApplicationMySqlTestDatabase.Now.AddHours(12);
            await using var apiContext = database.Context();
            await using var workerContext = database.Context();
            var version = await OfferPreviewAsync(apiContext, a, id);
            var gate = new GateUnitOfWork(new EfUnitOfWork(apiContext)) { Pause = true };
            using var timeout = Timeout();
            var handler = Respond(apiContext, a, gate, new OfferClock(deadline.AddTicks(-1)));
            var response = confirm ? handler.ConfirmAsync(id, version, timeout.Token) : handler.DeclineAsync(id, timeout.Token);
            await WaitFlushedAsync(response, gate, timeout.Token);
            var worker = ExpireOffer(workerContext, clock: new OfferClock(deadline)).HandleAsync(new(id, a.Owner), timeout.Token);
            try { await database.WaitForRowLockAsync(workerContext, timeout.Token); }
            finally { gate.Release.TrySetResult(); await ObserveAsync(response, worker); }
            Assert.True((await response).IsSuccess);
            Assert.False((await worker).Value);
            await using var check = database.Context();
            Assert.Equal(confirm ? ApplicationStatus.Confirmed : ApplicationStatus.Declined, (await check.Applications.FindAsync(id))!.Status);
            await AssertOfferEventsAsync(check, id, confirm ? "OFFER_CONFIRMED" : "OFFER_DECLINED");
            Assert.False(await check.ApplicationStatusHistories.AnyAsync(item => item.ApplicationId == id && item.NewStatus == "OFFER_EXPIRED"));
        }
    }

    [ApplicationMySqlFact]
    public async Task OfferExpiry_ReleasesLastReservationBeforeWaitingRecruiterSendsNewOffer()
    {
        var (a, id) = await SeedExpiredOfferAsync();
        var b = await database.SeedAsync();
        long pending;
        await using (var seed = database.Context()) pending = (await Apply(seed, b).HandleAsync(new(a.FirstShift, AiScreeningConsent: true))).Value;
        await using var workerContext = database.Context();
        await using var sendContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(workerContext)) { Pause = true };
        using var timeout = Timeout();
        var worker = ExpireOffer(workerContext, gate).HandleAsync(new(id, a.Owner), timeout.Token);
        await WaitFlushedAsync(worker, gate, timeout.Token);
        var send = SendOffer(sendContext, a).HandleAsync(new(a.JobId, pending), timeout.Token);
        try
        {
            var waiting = database.WaitForRowLockAsync(sendContext, timeout.Token, "jobs");
            if (await Task.WhenAny(send, waiting) == send) await send;
            await waiting;
        }
        finally { gate.Release.TrySetResult(); await ObserveAsync(worker, send); }
        Assert.True((await worker).Value);
        Assert.True((await send).IsSuccess);
        await using var check = database.Context();
        Assert.Equal(ApplicationStatus.Offered, (await check.Applications.FindAsync(pending))!.Status);
        Assert.Equal(1, await check.Applications.CountAsync(item => item.JobTimeSlotId == a.FirstShift && item.Status == ApplicationStatus.Offered));
        await AssertExpiredOfferAsync(a, id);
    }

    [ApplicationMySqlFact]
    public async Task OfferExpiry_PostFlushAndChildForeignKeyFailuresRollBackThenFreshScopeRetries()
    {
        foreach (var foreignKeyFailure in new[] { false, true })
        {
            var (a, id) = await SeedExpiredOfferAsync();
            await using (var context = database.Context())
            {
                var gate = new GateUnitOfWork(new EfUnitOfWork(context))
                {
                    FailAfterFlush = !foreignKeyFailure,
                    BeforeCommit = foreignKeyFailure ? () => context.NotificationOutboxes.Local.First().RecipientUserId = "nonexistent-user" : null
                };
                if (foreignKeyFailure)
                {
                    var error = await Assert.ThrowsAsync<DbUpdateException>(() => ExpireOffer(context, gate).HandleAsync(new(id, a.Owner)));
                    Assert.Equal(1452, Assert.IsType<MySqlException>(error.InnerException).Number);
                }
                else await Assert.ThrowsAsync<InjectedSaveFailure>(() => ExpireOffer(context, gate).HandleAsync(new(id, a.Owner)));
            }
            await AssertUnansweredAsync(a, id);
            await using var retry = database.Context();
            Assert.True((await ExpireOffer(retry).HandleAsync(new(id, a.Owner))).Value);
            await AssertExpiredOfferAsync(a, id);
        }
    }

    [ApplicationMySqlFact]
    public async Task OfferExpiry_CancelledLockWaitDoesNotLeakTransactionOrDuplicateEffects()
    {
        var (a, id) = await SeedExpiredOfferAsync();
        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext)) { Pause = true };
        using var timeout = Timeout();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
        var first = ExpireOffer(firstContext, gate).HandleAsync(new(id, a.Owner), timeout.Token);
        await WaitFlushedAsync(first, gate, timeout.Token);
        var second = ExpireOffer(secondContext).HandleAsync(new(id, a.Owner), cancellation.Token);
        try
        {
            await database.WaitForRowLockAsync(secondContext, timeout.Token);
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second);
        }
        finally { gate.Release.TrySetResult(); await ObserveAsync(first, second); }
        Assert.True((await first).Value);
        Assert.Null(secondContext.Database.CurrentTransaction);
        await AssertExpiredOfferAsync(a, id);
    }

    [ApplicationMySqlFact]
    public async Task OfferExpiry_RealWorkerScansAndProcessesWithFreshContextsAndRetryIsHarmless()
    {
        var (a, id) = await SeedExpiredOfferAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => database.Context());
        services.AddScoped<IApplicationRepository, ApplicationRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddSingleton<IClock>(new Clock());
        services.AddScoped<ExpireJobOfferHandler>();
        services.AddScoped<GetOfferExpirationCandidatesHandler>();
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var worker = new OfferExpirationWorker(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<OfferExpirationWorker>.Instance,
            Options.Create(new OfferExpirationOptions { BatchSize = 500 }));
        await worker.RunOnceAsync();
        await worker.RunOnceAsync();
        await AssertExpiredOfferAsync(a, id);
    }

    [ApplicationMySqlFact]
    public async Task OfferExpiry_ConfirmationAndOtherOfferExpirationRespectChangedImpactInEitherOrder()
    {
        foreach (var confirmFirst in new[] { true, false })
        {
            var (a, id) = await SeedResponseAsync();
            long other;
            await using (var seed = database.Context())
            {
                other = (await Apply(seed, a).HandleAsync(new(a.OverlappingShift, AiScreeningConsent: true))).Value;
                await MakeOfferAsync(seed, other);
                var row = (await seed.Applications.FindAsync(other))!;
                row.OfferedAtUtc = ApplicationMySqlTestDatabase.Now.AddHours(-11);
                row.OfferExpiresAtUtc = ApplicationMySqlTestDatabase.Now.AddHours(1);
                await seed.SaveChangesAsync();
            }
            await using var firstContext = database.Context();
            await using var secondContext = database.Context();
            var version = await OfferPreviewAsync(firstContext, a, id);
            var expiryClock = new OfferClock(ApplicationMySqlTestDatabase.Now.AddHours(1));
            var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext)) { Pause = true };
            using var timeout = Timeout();
            Task first = confirmFirst ? Respond(firstContext, a, gate).ConfirmAsync(id, version, timeout.Token) :
                ExpireOffer(firstContext, gate, expiryClock).HandleAsync(new(other, a.Owner), timeout.Token);
            await WaitFlushedAsync(first, gate, timeout.Token);
            var expire = confirmFirst ? ExpireOffer(secondContext, clock: expiryClock).HandleAsync(new(other, a.Owner), timeout.Token) : null;
            var confirm = !confirmFirst ? Respond(secondContext, a).ConfirmAsync(id, version, timeout.Token) : null;
            Task second = (Task?)expire ?? confirm!;
            try { await database.WaitForRowLockAsync(secondContext, timeout.Token); }
            finally { gate.Release.TrySetResult(); await ObserveAsync(first, second); }
            await first;
            if (confirmFirst) Assert.False((await expire!).Value);
            else Assert.Same(ErrorCode.OfferImpactChanged, (await Assert.ThrowsAsync<AppException>(() => confirm!)).ErrorCode);
            await using var check = database.Context();
            Assert.Equal(confirmFirst ? ApplicationStatus.CancelledConflict : ApplicationStatus.OfferExpired, (await check.Applications.FindAsync(other))!.Status);
            Assert.Equal(confirmFirst ? ApplicationStatus.Confirmed : ApplicationStatus.Offered, (await check.Applications.FindAsync(id))!.Status);
        }
    }

    private ExpireJobOfferHandler ExpireOffer(CampusJobDbContext context, IUnitOfWork? uow = null, IClock? clock = null)
        => new(new ApplicationRepository(context), uow ?? new EfUnitOfWork(context), clock ?? new Clock(), NullLogger<ExpireJobOfferHandler>.Instance);
    private async Task<(ApplicationScenario Scenario, long Id)> SeedExpiredOfferAsync()
    {
        var (a, id) = await SeedResponseAsync();
        await using var context = database.Context();
        var row = (await context.Applications.FindAsync(id))!;
        row.OfferedAtUtc = ApplicationMySqlTestDatabase.Now.AddHours(-12);
        row.OfferExpiresAtUtc = ApplicationMySqlTestDatabase.Now;
        await context.SaveChangesAsync();
        return (a, id);
    }
    private async Task AssertExpiredOfferAsync(ApplicationScenario a, long id)
    {
        await using var check = database.Context();
        var item = (await check.Applications.FindAsync(id))!;
        Assert.Equal(ApplicationStatus.OfferExpired, item.Status);
        Assert.Equal("OFFER_EXPIRED", item.StatusReason);
        Assert.Null(item.RespondedAtUtc);
        Assert.Null(item.ConfirmedAtUtc);
        Assert.Equal(a.OriginalCv, item.CvSnapshotUrl);
        var history = await check.ApplicationStatusHistories.Where(row => row.ApplicationId == id).OrderBy(row => row.Id).ToArrayAsync();
        Assert.Equal(2, history.Length);
        Assert.Null(history[1].ActorUserId);
        Assert.Equal("OFFER_EXPIRED", history[1].NewStatus);
        await AssertOfferEventsAsync(check, id, "APPLICATION_OFFER_EXPIRED", "APPLICATION_OFFER_EXPIRED");
        var outbox = await check.NotificationOutboxes.Where(row => row.ApplicationId == id &&
            row.EventType == "APPLICATION_OFFER_EXPIRED").ToArrayAsync();
        Assert.Equal(2, outbox.Length);
        Assert.Equal(2, outbox.Select(row => row.RecipientUserId).Distinct().Count());
        Assert.All(outbox, row => Assert.Equal(NotificationOutboxDeliveryStatus.Pending, row.DeliveryStatus));
        Assert.Equal(1, await check.AiScreeningTasks.CountAsync(row => row.ApplicationId == id));
        Assert.Equal(1, (await check.JobTimeSlots.FindAsync(a.FirstShift))!.Vacancies);
    }
}
