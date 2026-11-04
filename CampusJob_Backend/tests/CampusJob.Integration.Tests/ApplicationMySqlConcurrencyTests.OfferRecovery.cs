using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Entities;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Integration.Tests;

public partial class ApplicationMySqlConcurrencyTests
{
    [ApplicationMySqlFact]
    public async Task OfferRecovery_RealDeadlockVictimRollsBackAndFreshScopeCanExpireOnce()
    {
        var (a, id) = await SeedExpiredOfferAsync();
        var unrelated = await database.SeedAsync();
        await using var legacy = database.Context();
        await using var workerContext = database.Context();
        var legacyUow = new EfUnitOfWork(legacy);
        using var timeout = Timeout();
        await legacyUow.BeginReadCommittedTransactionAsync(timeout.Token);
        // Give this deliberately inverted legacy writer a heavier undo log, so InnoDB
        // chooses the smaller offer transaction as the deadlock victim deterministically.
        legacy.Notifications.AddRange(Enumerable.Range(0, 40).Select(_ => new Notification
        { UserId = unrelated.Owner, NotificationType = "TEST_DEADLOCK", Title = "Temporary", Content = "Rollback fixture" }));
        await legacyUow.SaveChangesAsync(timeout.Token);
        await legacy.Applications.FromSqlInterpolated($"SELECT * FROM applications WHERE id = {id} FOR UPDATE")
            .AsNoTracking().ToListAsync(timeout.Token);
        var worker = ExpireOffer(workerContext).HandleAsync(new(id, a.Owner), timeout.Token);
        try
        {
            await database.WaitForRowLockAsync(workerContext, timeout.Token, "applications");
            // The offer transaction owns this seeker; the legacy writer owns its application.
            // This creates a real InnoDB cycle, without weakening the production lock order.
            await legacy.JobSeekers.FromSqlInterpolated($"SELECT * FROM jobseeker WHERE id = {a.Owner} FOR UPDATE")
                .AsNoTracking().ToListAsync(timeout.Token);
            var error = await Assert.ThrowsAsync<AppException>(() => worker);
            Assert.Same(ErrorCode.ApplicationConcurrencyConflict, error.ErrorCode);
        }
        finally
        {
            await legacyUow.RollbackTransactionAsync(CancellationToken.None);
            await ObserveAsync(worker);
        }
        Assert.Null(workerContext.Database.CurrentTransaction);
        await AssertUnansweredAsync(a, id);
        await using var retry = database.Context();
        Assert.True((await ExpireOffer(retry).HandleAsync(new(id, a.Owner))).Value);
        await AssertExpiredOfferAsync(a, id);
        Assert.False(await retry.Notifications.AnyAsync(item => item.UserId == unrelated.Owner && item.NotificationType == "TEST_DEADLOCK"));
    }
}
