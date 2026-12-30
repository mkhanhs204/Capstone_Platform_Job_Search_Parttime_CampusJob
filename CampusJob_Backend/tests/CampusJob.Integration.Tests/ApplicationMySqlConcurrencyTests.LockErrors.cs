using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Entities;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace CampusJob.Integration.Tests;

// Real InnoDB lock errors. Pomelo reports transient ones inside an InvalidOperationException.
public partial class ApplicationMySqlConcurrencyTests
{
    [ApplicationMySqlFact]
    public Task SaveChanges_RealDeadlockVictim_ReturnsConcurrencyConflict() =>
        AssertSaveDeadlockAsync((uow, token) => uow.SaveChangesAsync(token));

    [ApplicationMySqlFact]
    public Task CommitTransaction_RealDeadlockVictim_ReturnsConcurrencyConflict() =>
        AssertSaveDeadlockAsync((uow, token) => uow.CommitTransactionAsync(token));

    [ApplicationMySqlFact]
    public async Task SaveChanges_LockWaitTimeout_KeepsOriginalException()
    {
        var a = await database.SeedAsync();
        await using var blocker = database.Context();
        await using var context = database.Context();
        using var timeout = Timeout();
        await using var blocking = await blocker.Database.BeginTransactionAsync(timeout.Token);
        await LockSeekerAsync(blocker, a.Owner, timeout.Token);
        var uow = new EfUnitOfWork(context);
        await uow.BeginTransactionAsync(timeout.Token);
        await context.Database.ExecuteSqlRawAsync("SET SESSION innodb_lock_wait_timeout = 1", timeout.Token);
        (await context.JobSeekers.SingleAsync(item => item.Id == a.Owner, timeout.Token)).SelfIntroduction = "waiting";

        // Same wrapper as a deadlock, but a different error: it must not be reported as a deadlock.
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => uow.SaveChangesAsync(timeout.Token));

        var update = Assert.IsType<DbUpdateException>(error.InnerException);
        Assert.Equal(1205, Assert.IsType<MySqlException>(update.InnerException).Number);
        await uow.RollbackTransactionAsync(timeout.Token);
    }

    [ApplicationMySqlFact]
    public async Task OfferSnapshot_RealDeadlockOnJobLock_ReturnsApplicationConcurrencyConflict()
    {
        var (a, id) = await SeedExpiredOfferAsync();
        await using var heavy = database.Context();
        await using var context = database.Context();
        using var timeout = Timeout();
        var heavyUow = await BeginHeavyTransactionAsync(heavy, timeout.Token);
        var uow = new EfUnitOfWork(context);
        Task? snapshot = null;
        try
        {
            await LockJobAsync(heavy, a.JobId, timeout.Token);
            await uow.BeginReadCommittedTransactionAsync(timeout.Token);
            // Locks the seeker, then waits for the job. The heavy transaction closes the cycle.
            snapshot = new ApplicationRepository(context).GetSeekerOfferMutationSnapshotAsync(a.Owner, id, timeout.Token);
            await database.WaitForRowLockAsync(context, timeout.Token, "jobs");
            await LockSeekerAsync(heavy, a.Owner, timeout.Token);

            var error = await Assert.ThrowsAsync<AppException>(() => snapshot);
            Assert.Same(ErrorCode.ApplicationConcurrencyConflict, error.ErrorCode);
        }
        finally
        {
            await heavyUow.RollbackTransactionAsync(CancellationToken.None);
            if (snapshot is not null) await ObserveAsync(snapshot);
            await uow.RollbackTransactionAsync(CancellationToken.None);
        }
    }

    [ApplicationMySqlFact]
    public async Task OfferSnapshot_LockWaitTimeoutOnJobLock_ReturnsApplicationConcurrencyConflict()
    {
        var (a, id) = await SeedExpiredOfferAsync();
        await using var blocker = database.Context();
        await using var context = database.Context();
        using var timeout = Timeout();
        await using var blocking = await blocker.Database.BeginTransactionAsync(timeout.Token);
        await LockJobAsync(blocker, a.JobId, timeout.Token);
        var uow = new EfUnitOfWork(context);
        await uow.BeginReadCommittedTransactionAsync(timeout.Token);
        await context.Database.ExecuteSqlRawAsync("SET SESSION innodb_lock_wait_timeout = 1", timeout.Token);

        var error = await Assert.ThrowsAsync<AppException>(() =>
            new ApplicationRepository(context).GetSeekerOfferMutationSnapshotAsync(a.Owner, id, timeout.Token));

        Assert.Same(ErrorCode.ApplicationConcurrencyConflict, error.ErrorCode);
        await uow.RollbackTransactionAsync(timeout.Token);
    }

    private async Task AssertSaveDeadlockAsync(Func<EfUnitOfWork, CancellationToken, Task> save)
    {
        var a = await database.SeedAsync();
        var b = await database.SeedAsync();
        await using var heavy = database.Context();
        await using var context = database.Context();
        using var timeout = Timeout();
        var heavyUow = await BeginHeavyTransactionAsync(heavy, timeout.Token);
        var uow = new EfUnitOfWork(context);
        Task? saving = null;
        try
        {
            await LockSeekerAsync(heavy, a.Owner, timeout.Token);
            await uow.BeginTransactionAsync(timeout.Token);
            await LockSeekerAsync(context, b.Owner, timeout.Token);
            (await context.JobSeekers.SingleAsync(item => item.Id == a.Owner, timeout.Token)).SelfIntroduction = "victim";
            // The save holds B and waits for A. The heavy transaction holds A and then asks for B.
            saving = save(uow, timeout.Token);
            await database.WaitForRowLockAsync(context, timeout.Token);
            await LockSeekerAsync(heavy, b.Owner, timeout.Token);

            var error = await Assert.ThrowsAsync<AppException>(() => saving);
            Assert.Same(ErrorCode.ConcurrencyConflict, error.ErrorCode);
        }
        finally
        {
            await heavyUow.RollbackTransactionAsync(CancellationToken.None);
            if (saving is not null) await ObserveAsync(saving);
            await uow.RollbackTransactionAsync(CancellationToken.None);
        }
        await using var check = database.Context();
        Assert.Null((await check.JobSeekers.AsNoTracking().SingleAsync(item => item.Id == a.Owner)).SelfIntroduction);
    }

    // InnoDB rolls back the lighter transaction, so a larger undo log makes the other side the victim.
    private async Task<EfUnitOfWork> BeginHeavyTransactionAsync(CampusJobDbContext context, CancellationToken token)
    {
        var unrelated = await database.SeedAsync();
        var uow = new EfUnitOfWork(context);
        await uow.BeginReadCommittedTransactionAsync(token);
        context.Notifications.AddRange(Enumerable.Range(0, 40).Select(_ => new Notification
        { UserId = unrelated.Owner, NotificationType = "TEST_DEADLOCK", Title = "Temporary", Content = "Rollback fixture" }));
        await uow.SaveChangesAsync(token);
        return uow;
    }

    private static Task LockSeekerAsync(CampusJobDbContext context, string id, CancellationToken token) =>
        context.JobSeekers.FromSqlInterpolated($"SELECT * FROM jobseeker WHERE id = {id} FOR UPDATE").AsNoTracking().ToListAsync(token);

    private static Task LockJobAsync(CampusJobDbContext context, long id, CancellationToken token) =>
        context.Jobs.FromSqlInterpolated($"SELECT * FROM jobs WHERE id = {id} FOR UPDATE").AsNoTracking().ToListAsync(token);
}
