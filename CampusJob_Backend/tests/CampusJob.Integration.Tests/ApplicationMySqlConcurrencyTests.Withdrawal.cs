using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Applications.Commands.WithdrawApplication;
using CampusJob.Application.Features.Jobs.Commands.RejectCandidate;
using CampusJob.Application.Features.Jobs.Commands.SendJobOffer;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public partial class ApplicationMySqlConcurrencyTests
{
    [Fact]
    public async Task WithdrawalMutationRead_RequiresTransactionAndStatusIsConcurrencyToken()
    {
        await using var context = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=localhost;Database=unused;Uid=unused;", new MySqlServerVersion(new Version(8, 0, 21)),
                mysql => mysql.UseNetTopologySuite()).Options);
        Assert.True(context.Model.FindEntityType(typeof(JobApplication))!.FindProperty(nameof(JobApplication.Status))!.IsConcurrencyToken);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ApplicationRepository(context).GetMyApplicationForUpdateAsync(1, "owner"));
    }

    [ApplicationMySqlFact]
    public async Task ConcurrentWithdrawals_OnlyOneCommitsHistoryNotificationAndOutbox()
    {
        var (scenario, id) = await CreateWithdrawalScenarioAsync();
        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext)) { Pause = true };
        var cv = new SignallingCvRepository(new JobSeekerCvRepository(secondContext));
        using var timeout = Timeout();
        var first = Withdraw(firstContext, scenario, gate).HandleAsync(new(id), timeout.Token);
        await WaitFlushedAsync(first, gate, timeout.Token);
        var second = Withdraw(secondContext, scenario, cv: cv).HandleAsync(new(id), timeout.Token);
        await AssertBlockedAndReleaseAsync(secondContext, cv, gate, first, second, timeout.Token);
        Assert.True((await first).IsSuccess);
        Assert.Same(ErrorCode.ApplicationInvalidStateTransition, (await Assert.ThrowsAsync<AppException>(() => second)).ErrorCode);
        await AssertWithdrawnAsync(scenario, id);
    }

    [ApplicationMySqlFact]
    public Task WithdrawalWinningAgainstStaleOffer_RejectsOverwriteAndRollsBackOfferSideEffects() =>
        AssertWithdrawalWinsRecruiterRaceAsync(reject: false);

    [ApplicationMySqlFact]
    public Task WithdrawalWinningAgainstStaleRejection_RejectsOverwriteAndRollsBackRejectionSideEffects() =>
        AssertWithdrawalWinsRecruiterRaceAsync(reject: true);

    private async Task AssertWithdrawalWinsRecruiterRaceAsync(bool reject)
    {
        var (scenario, id) = await CreateWithdrawalScenarioAsync();
        await using var withdrawalContext = database.Context();
        await using var recruiterContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(withdrawalContext)) { Pause = true };
        var recruiterCommit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var recruiterUow = new GateUnitOfWork(new EfUnitOfWork(recruiterContext)) { BeforeCommit = () => recruiterCommit.TrySetResult() };
        var recruiterId = await RecruiterIdAsync(scenario);
        using var timeout = Timeout();
        var withdrawal = Withdraw(withdrawalContext, scenario, gate).HandleAsync(new(id), timeout.Token);
        await WaitFlushedAsync(withdrawal, gate, timeout.Token);
        Task recruiter = reject
            ? new RejectCandidateHandler(new Actor(recruiterId), new JobRepository(recruiterContext), new ApplicationRepository(recruiterContext), recruiterUow)
                .HandleAsync(new("Recruiter decision", scenario.JobId, id), timeout.Token)
            : new SendJobOfferHandler(new Actor(recruiterId), new JobRepository(recruiterContext), new ApplicationRepository(recruiterContext), recruiterUow)
                .HandleAsync(new(scenario.JobId, id), timeout.Token);
        try
        {
            await Task.WhenAny(recruiter, recruiterCommit.Task).WaitAsync(timeout.Token);
            if (recruiter.IsCompleted) await recruiter;
            await recruiterCommit.Task.WaitAsync(timeout.Token);
            await database.WaitForRowLockAsync(recruiterContext, timeout.Token, "applications");
            Assert.False(recruiter.IsCompleted);
        }
        finally { gate.Release.TrySetResult(); await ObserveAsync(withdrawal, recruiter); }
        Assert.True((await withdrawal).IsSuccess);
        var error = await Assert.ThrowsAsync<AppException>(() => recruiter);
        Assert.Same(ErrorCode.ApplicationConcurrencyConflict, error.ErrorCode);
        await AssertWithdrawnAsync(scenario, id);
    }

    [ApplicationMySqlFact]
    public async Task OfferWinningAgainstWithdrawal_WithdrawReadsFreshOfferedStateAndRejects()
    {
        var (scenario, id) = await CreateWithdrawalScenarioAsync();
        await using var offerContext = database.Context();
        await using var withdrawalContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(offerContext)) { Pause = true };
        var cv = new SignallingCvRepository(new JobSeekerCvRepository(withdrawalContext));
        var recruiterId = await RecruiterIdAsync(scenario);
        using var timeout = Timeout();
        var offer = new SendJobOfferHandler(new Actor(recruiterId), new JobRepository(offerContext), new ApplicationRepository(offerContext), gate)
            .HandleAsync(new(scenario.JobId, id), timeout.Token);
        await WaitFlushedAsync(offer, gate, timeout.Token);
        var withdrawal = Withdraw(withdrawalContext, scenario, cv: cv).HandleAsync(new(id), timeout.Token);
        try
        {
            await cv.Attempted.Task.WaitAsync(timeout.Token);
            // The offer's FK checks also retain a shared owner-row lock until commit.
            await database.WaitForRowLockAsync(withdrawalContext, timeout.Token);
            Assert.False(withdrawal.IsCompleted);
        }
        finally { gate.Release.TrySetResult(); await ObserveAsync(offer, withdrawal); }
        Assert.True((await offer).IsSuccess);
        Assert.Same(ErrorCode.ApplicationInvalidStateTransition, (await Assert.ThrowsAsync<AppException>(() => withdrawal)).ErrorCode);
        await using var check = database.Context();
        Assert.Equal(ApplicationStatus.Offered, (await check.Applications.FindAsync(id))!.Status);
        Assert.Equal(2, await check.ApplicationStatusHistories.CountAsync(item => item.ApplicationId == id));
        Assert.Equal("APPLICATION_OFFERED", (await check.NotificationOutboxes.SingleAsync(item => item.ApplicationId == id)).EventType);
        Assert.Equal(1, await check.Notifications.CountAsync(item => item.UserId == scenario.Owner));
    }

    [ApplicationMySqlFact]
    public async Task WithdrawalSqlFlushFailure_RollsBackStateHistoryNotificationAndOutbox()
    {
        var (scenario, id) = await CreateWithdrawalScenarioAsync();
        await using (var context = database.Context())
        {
            var gate = new GateUnitOfWork(new EfUnitOfWork(context)) { FailAfterFlush = true };
            await Assert.ThrowsAsync<InjectedSaveFailure>(() => Withdraw(context, scenario, gate).HandleAsync(new(id)));
            Assert.True(gate.Flushed.Task.IsCompletedSuccessfully);
        }
        await AssertPendingWithoutWithdrawalAsync(scenario, id);
        await using var retry = database.Context();
        Assert.True((await Withdraw(retry, scenario).HandleAsync(new(id))).IsSuccess);
        await AssertWithdrawnAsync(scenario, id);
    }

    [ApplicationMySqlFact]
    public async Task WithdrawalOutboxForeignKeyFailure_RollsBackTheWholeBusinessTransaction()
    {
        var (scenario, id) = await CreateWithdrawalScenarioAsync();
        await using (var context = database.Context())
        {
            var gate = new GateUnitOfWork(new EfUnitOfWork(context))
            {
                DirectCommit = true,
                BeforeCommit = () => context.ChangeTracker.Entries<CampusJob.Domain.Entities.NotificationOutbox>().Single().Entity.RecipientUserId = "missing-user"
            };
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => Withdraw(context, scenario, gate).HandleAsync(new(id)));
            Assert.Equal(1452, Assert.IsType<MySqlException>(error.InnerException).Number);
        }
        await AssertPendingWithoutWithdrawalAsync(scenario, id);
    }

    [ApplicationMySqlFact]
    public async Task WithdrawalCancelledWhileWaiting_DoesNotDuplicateCommittedSideEffects()
    {
        var (scenario, id) = await CreateWithdrawalScenarioAsync();
        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext)) { Pause = true };
        var cv = new SignallingCvRepository(new JobSeekerCvRepository(secondContext));
        using var timeout = Timeout();
        using var cancelled = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
        var first = Withdraw(firstContext, scenario, gate).HandleAsync(new(id), timeout.Token);
        await WaitFlushedAsync(first, gate, timeout.Token);
        var second = Withdraw(secondContext, scenario, cv: cv).HandleAsync(new(id), cancelled.Token);
        try
        {
            await cv.Attempted.Task.WaitAsync(timeout.Token);
            await database.WaitForRowLockAsync(secondContext, timeout.Token);
            cancelled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second);
        }
        finally { gate.Release.TrySetResult(); await ObserveAsync(first, second); }
        Assert.True((await first).IsSuccess);
        await AssertWithdrawnAsync(scenario, id);
    }

    [ApplicationMySqlFact]
    public async Task MutationRead_RefreshesPreviouslyTrackedStateBeforeCheckingWithdrawal()
    {
        var (scenario, id) = await CreateWithdrawalScenarioAsync();
        await using var stale = database.Context();
        Assert.Equal(ApplicationStatus.Pending, (await new ApplicationRepository(stale).GetByIdAsync(id))!.Status);
        await using (var changed = database.Context())
        {
            (await changed.Applications.FindAsync(id))!.MoveToTestStatus(ApplicationStatus.Offered);
            await changed.SaveChangesAsync();
        }
        var error = await Assert.ThrowsAsync<AppException>(() => Withdraw(stale, scenario).HandleAsync(new(id)));
        Assert.Same(ErrorCode.ApplicationInvalidStateTransition, error.ErrorCode);
        Assert.Empty(stale.ChangeTracker.Entries<CampusJob.Domain.Entities.NotificationOutbox>());
    }

    private WithdrawApplicationHandler Withdraw(CampusJobDbContext context, ApplicationScenario scenario,
        IUnitOfWork? uow = null, IJobSeekerCvRepository? cv = null, IApplicationRepository? repository = null) =>
        new(repository ?? new ApplicationRepository(context), uow ?? new EfUnitOfWork(context), new Actor(scenario.Owner),
            new UserRepository(context), cv ?? new JobSeekerCvRepository(context), new Clock());

    private async Task<(ApplicationScenario Scenario, long Id)> CreateWithdrawalScenarioAsync()
    {
        var scenario = await database.SeedAsync();
        await using var context = database.Context();
        // Recruiter handlers currently use wall-clock UTC; keep their test shifts in the future.
        foreach (var shift in await context.JobTimeSlots.Where(item => item.JobId == scenario.JobId).ToArrayAsync())
            shift.WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(2);
        await context.SaveChangesAsync();
        var application = await Apply(context, scenario).HandleAsync(new(scenario.FirstShift, AttachCurrentCv: true));
        return (scenario, application.Value);
    }

    private async Task<string> RecruiterIdAsync(ApplicationScenario scenario)
    {
        await using var read = database.Context();
        return (await read.Jobs.FindAsync(scenario.JobId))!.RecruiterId;
    }

    private async Task AssertWithdrawnAsync(ApplicationScenario scenario, long id)
    {
        await using var read = database.Context();
        var application = (await read.Applications.FindAsync(id))!;
        Assert.Equal(ApplicationStatus.Withdrawn, application.Status);
        Assert.Equal("MANUAL_WITHDRAWAL", application.StatusReason);
        Assert.Equal(scenario.OriginalCv, application.CvSnapshotUrl);
        var history = await read.ApplicationStatusHistories.Where(item => item.ApplicationId == id).OrderBy(item => item.Id).ToArrayAsync();
        Assert.Equal(2, history.Length);
        Assert.Equal("WITHDRAWN", history[1].NewStatus);
        Assert.Equal("MANUAL_WITHDRAWAL", history[1].ReasonCode);
        var outbox = await read.NotificationOutboxes.SingleAsync(item => item.ApplicationId == id);
        Assert.Equal("APPLICATION_WITHDRAWN", outbox.EventType);
        Assert.Equal(NotificationOutboxDeliveryStatus.Pending, outbox.DeliveryStatus);
        Assert.Equal(ApplicationMySqlTestDatabase.Now, outbox.CreatedAtUtc);
        var recruiterId = await RecruiterIdAsync(scenario);
        Assert.Equal(recruiterId, outbox.RecipientUserId);
        Assert.Equal(1, await read.Notifications.CountAsync(item => item.UserId == recruiterId));
        Assert.Equal(1, (await read.JobTimeSlots.FindAsync(scenario.FirstShift))!.Vacancies);
        Assert.Equal(1, await read.AiScreeningTasks.CountAsync(item => item.ApplicationId == id));
        Assert.Empty(_storage.Deleted);
    }

    private async Task AssertPendingWithoutWithdrawalAsync(ApplicationScenario scenario, long id)
    {
        await using var read = database.Context();
        Assert.Equal(ApplicationStatus.Pending, (await read.Applications.FindAsync(id))!.Status);
        Assert.Equal(scenario.OriginalCv, (await read.Applications.FindAsync(id))!.CvSnapshotUrl);
        Assert.Equal(1, await read.ApplicationStatusHistories.CountAsync(item => item.ApplicationId == id));
        Assert.Equal(0, await read.NotificationOutboxes.CountAsync(item => item.ApplicationId == id));
        var recruiterId = await RecruiterIdAsync(scenario);
        Assert.Equal(0, await read.Notifications.CountAsync(item => item.UserId == recruiterId));
    }

}
