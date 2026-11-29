using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Jobs.Commands.AutoCompleteOverdueApplications;
using CampusJob.Application.Features.Jobs.Commands.ConfirmJobCompletion;
using CampusJob.Application.Features.Jobs.Commands.ExpireOverdueJobs;
using CampusJob.Application.Features.Jobs.Commands.ReportCandidateNoShow;
using CampusJob.Application.Features.Jobs.Commands.SendPostJobReviewReminders;
using CampusJob.Application.Features.Jobs.Queries.GetAutoCompletionCandidates;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MySqlConnector;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public partial class ApplicationMySqlConcurrencyTests
{
    [ApplicationMySqlFact]
    public async Task AutoCompletion_RealBoundarySnapshotAndRepeatedCallPreserveOneAtomicOutcome()
    {
        var data = await CreateAutoCompletionScenarioAsync();
        await using (var early = database.Context())
            Assert.False((await AutoComplete(early, data, now: data.Due.AddTicks(-10)).HandleAsync(new(data.Id, data.Source.Owner))).Value);
        await AssertConfirmedWithoutOutcomeAsync(data);
        await using (var context = database.Context())
            Assert.True((await AutoComplete(context, data).HandleAsync(new(data.Id, data.Source.Owner))).Value);
        await using (var repeated = database.Context())
            Assert.False((await AutoComplete(repeated, data).HandleAsync(new(data.Id, data.Source.Owner))).Value);
        await AssertAutoCompletedAsync(data);
        await using var read = database.Context();
        var stats = await new ApplicationRepository(read).GetCandidatesReputationStatsAsync([data.Source.Owner]);
        Assert.Equal(1, stats[data.Source.Owner].CompletedCount);
        Assert.Equal(0, stats[data.Source.Owner].NoShowCount);
    }

    [ApplicationMySqlFact]
    public async Task AutoCompletion_CandidateSqlUsesVietnamCutoffAndKeysetWithoutTracking()
    {
        var data = await CreateAutoCompletionScenarioAsync();
        await using (var seed = database.Context())
        {
            var shift = (await seed.JobTimeSlots.FindAsync(data.Source.OverlappingShift))!;
            var first = (await seed.JobTimeSlots.FindAsync(data.Source.FirstShift))!;
            shift.WorkDate = first.WorkDate;
            shift.StartTime = first.StartTime;
            shift.EndTime = first.EndTime.Add(TimeSpan.FromSeconds(1));
            var late = new JobApplication { JobId = data.Source.JobId, JobTimeSlotId = shift.Id, JobSeekerId = data.Source.Owner };
            late.MoveToTestStatus(ApplicationStatus.Confirmed);
            seed.Applications.Add(late);
            await seed.SaveChangesAsync();
        }
        await using var context = database.Context();
        var repository = new ApplicationRepository(context);
        var cutoff = data.Due.Subtract(ApplicationAutoCompletionPolicy.GracePeriod);
        var candidates = await repository.GetConfirmedApplicationsOverdueForCompletionAsync(cutoff, 1, afterApplicationId: data.Id - 1);
        Assert.Equal(data.Id, Assert.Single(candidates).Id);
        Assert.Empty(await repository.GetConfirmedApplicationsOverdueForCompletionAsync(cutoff, 1, afterApplicationId: data.Id));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [ApplicationMySqlFact]
    public async Task AutoCompletion_TwoWorkersWaitForOwnerAndCommitOneOutcome()
    {
        var data = await CreateAutoCompletionScenarioAsync();
        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext)) { Pause = true };
        var cv = new SignallingCvRepository(new JobSeekerCvRepository(secondContext));
        using var timeout = Timeout();
        var first = AutoComplete(firstContext, data, gate).HandleAsync(new(data.Id, data.Source.Owner), timeout.Token);
        await WaitFlushedAsync(first, gate, timeout.Token);
        var second = AutoComplete(secondContext, data, cv: cv).HandleAsync(new(data.Id, data.Source.Owner), timeout.Token);
        await AssertBlockedAndReleaseAsync(secondContext, cv, gate, first, second, timeout.Token);
        Assert.True((await first).Value);
        Assert.False((await second).Value);
        await AssertAutoCompletedAsync(data);
    }

    [ApplicationMySqlFact]
    public Task AutoCompletion_WinsAgainstStaleRecruiterNoShowWithoutMixedOutcomes() =>
        AssertAutomaticCompletionWinsAsync(noShow: true);

    [ApplicationMySqlFact]
    public Task AutoCompletion_WinsAgainstStaleManualCompletionWithoutDuplicateEvent() =>
        AssertAutomaticCompletionWinsAsync(noShow: false);

    private async Task AssertAutomaticCompletionWinsAsync(bool noShow)
    {
        var data = await CreateAutoCompletionScenarioAsync(daysAgo: 2);
        await using var workerContext = database.Context();
        await using var recruiterContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(workerContext)) { Pause = true };
        var recruiterUow = new EfUnitOfWork(recruiterContext);
        var recruiterId = await RecruiterIdAsync(data.Source);
        using var timeout = Timeout();
        var worker = AutoComplete(workerContext, data, gate).HandleAsync(new(data.Id, data.Source.Owner), timeout.Token);
        await WaitFlushedAsync(worker, gate, timeout.Token);
        var recruiter = RecruiterOutcomeAsync(recruiterContext, data, recruiterId, noShow, recruiterUow, timeout.Token);
        try
        {
            // Recruiter now waits on the same owner lock before re-reading the outcome.
            await database.WaitForRowLockAsync(recruiterContext, timeout.Token, "jobseeker");
            Assert.False(recruiter.IsCompleted);
        }
        finally { gate.Release.TrySetResult(); await ObserveAsync(worker, recruiter); }
        Assert.True((await worker).Value);
        var error = await Assert.ThrowsAsync<AppException>(() => recruiter);
        Assert.Same(ErrorCode.ApplicationInvalidStateTransition, error.ErrorCode);
        await AssertAutoCompletedAsync(data);
    }

    [ApplicationMySqlFact]
    public Task AutoCompletion_RecruiterNoShowWinsAndWorkerRefreshesTrackedState() =>
        AssertRecruiterOutcomeWinsAsync(noShow: true);

    [ApplicationMySqlFact]
    public Task AutoCompletion_ManualCompletionWinsAndWorkerDoesNotRepeatSideEffects() =>
        AssertRecruiterOutcomeWinsAsync(noShow: false);

    private async Task AssertRecruiterOutcomeWinsAsync(bool noShow)
    {
        var data = await CreateAutoCompletionScenarioAsync(daysAgo: 2);
        await using var recruiterContext = database.Context();
        await using var workerContext = database.Context();
        Assert.Equal(ApplicationStatus.Confirmed, (await new ApplicationRepository(workerContext).GetByIdAsync(data.Id))!.Status);
        var gate = new GateUnitOfWork(new EfUnitOfWork(recruiterContext)) { Pause = true };
        var cv = new SignallingCvRepository(new JobSeekerCvRepository(workerContext));
        var recruiterId = await RecruiterIdAsync(data.Source);
        using var timeout = Timeout();
        var recruiter = RecruiterOutcomeAsync(recruiterContext, data, recruiterId, noShow, gate, timeout.Token);
        await WaitFlushedAsync(recruiter, gate, timeout.Token);
        var worker = AutoComplete(workerContext, data, cv: cv).HandleAsync(new(data.Id, data.Source.Owner), timeout.Token);
        await AssertBlockedAndReleaseAsync(workerContext, cv, gate, recruiter, worker, timeout.Token);
        await recruiter;
        Assert.False((await worker).Value);
        await using var read = database.Context();
        var application = (await read.Applications.FindAsync(data.Id))!;
        Assert.Equal(noShow ? ApplicationStatus.NoShow : ApplicationStatus.Completed, application.Status);
        Assert.Equal(noShow ? "CANDIDATE_NO_SHOW" : "SHIFT_COMPLETED", application.StatusReason);
        var history = await read.ApplicationStatusHistories.Where(item => item.ApplicationId == data.Id).OrderBy(item => item.Id).ToArrayAsync();
        Assert.Equal(2, history.Length);
        Assert.Equal(recruiterId, history[1].ActorUserId);
        Assert.Equal(1, await read.NotificationOutboxes.CountAsync(item => item.ApplicationId == data.Id));
        Assert.Equal(1, await read.Notifications.CountAsync(item => item.UserId == data.Source.Owner));
    }

    [ApplicationMySqlFact]
    public async Task AutoCompletion_FailureAfterSqlFlushRollsBackAndFreshScopeCanRetry()
    {
        var data = await CreateAutoCompletionScenarioAsync();
        await using (var context = database.Context())
        {
            var gate = new GateUnitOfWork(new EfUnitOfWork(context)) { FailAfterFlush = true };
            await Assert.ThrowsAsync<InjectedSaveFailure>(() => AutoComplete(context, data, gate).HandleAsync(new(data.Id, data.Source.Owner)));
            Assert.True(gate.Flushed.Task.IsCompletedSuccessfully);
        }
        await AssertConfirmedWithoutOutcomeAsync(data);
        await using (var retry = database.Context())
            Assert.True((await AutoComplete(retry, data).HandleAsync(new(data.Id, data.Source.Owner))).Value);
        await AssertAutoCompletedAsync(data);
    }

    [ApplicationMySqlFact]
    public async Task AutoCompletion_OutboxForeignKeyFailureRollsBackEntireTransaction()
    {
        var data = await CreateAutoCompletionScenarioAsync();
        await using (var context = database.Context())
        {
            var gate = new GateUnitOfWork(new EfUnitOfWork(context))
            {
                DirectCommit = true,
                BeforeCommit = () => context.ChangeTracker.Entries<NotificationOutbox>().Single().Entity.RecipientUserId = "missing-user"
            };
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => AutoComplete(context, data, gate).HandleAsync(new(data.Id, data.Source.Owner)));
            Assert.Equal(1452, Assert.IsType<MySqlException>(error.InnerException).Number);
        }
        await AssertConfirmedWithoutOutcomeAsync(data);
    }

    [ApplicationMySqlFact]
    public async Task AutoCompletion_CancellationAfterFlushRollsBackStateHistoryAndOutbox()
    {
        var data = await CreateAutoCompletionScenarioAsync();
        await using (var context = database.Context())
        {
            using var cancelled = new CancellationTokenSource();
            var gate = new GateUnitOfWork(new EfUnitOfWork(context)) { Pause = true };
            var worker = AutoComplete(context, data, gate).HandleAsync(new(data.Id, data.Source.Owner), cancelled.Token);
            using var timeout = Timeout();
            await WaitFlushedAsync(worker, gate, timeout.Token);
            cancelled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => worker);
        }
        await AssertConfirmedWithoutOutcomeAsync(data);
    }

    [ApplicationMySqlFact]
    public async Task AutoCompletion_CancelledWaiterDoesNotDuplicateFirstWorkerOutcome()
    {
        var data = await CreateAutoCompletionScenarioAsync();
        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext)) { Pause = true };
        var cv = new SignallingCvRepository(new JobSeekerCvRepository(secondContext));
        using var timeout = Timeout();
        using var cancelled = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
        var first = AutoComplete(firstContext, data, gate).HandleAsync(new(data.Id, data.Source.Owner), timeout.Token);
        await WaitFlushedAsync(first, gate, timeout.Token);
        var second = AutoComplete(secondContext, data, cv: cv).HandleAsync(new(data.Id, data.Source.Owner), cancelled.Token);
        try
        {
            await cv.Attempted.Task.WaitAsync(timeout.Token);
            await database.WaitForRowLockAsync(secondContext, timeout.Token);
            cancelled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second);
        }
        finally { gate.Release.TrySetResult(); await ObserveAsync(first, second); }
        Assert.True((await first).Value);
        await AssertAutoCompletedAsync(data);
    }

    [ApplicationMySqlFact]
    public async Task AutoCompletion_RefreshesPreviouslyTrackedShiftBeforeCheckingDeadline()
    {
        var data = await CreateAutoCompletionScenarioAsync();
        await using var stale = database.Context();
        await new ApplicationRepository(stale).GetByIdAsync(data.Id);
        await using (var changed = database.Context())
        {
            var shift = (await changed.JobTimeSlots.FindAsync(data.Source.FirstShift))!;
            shift.EndTime = shift.EndTime.Add(TimeSpan.FromHours(1));
            await changed.SaveChangesAsync();
        }
        Assert.False((await AutoComplete(stale, data).HandleAsync(new(data.Id, data.Source.Owner))).Value);
        await AssertConfirmedWithoutOutcomeAsync(data);
    }

    [ApplicationMySqlFact]
    public async Task AutoCompletion_RealWorkerIsolatesFailedBatchAndRetriesAfterCursorWrap()
    {
        var isolated = new ApplicationMySqlTestDatabase();
        await isolated.InitializeAsync();
        try
        {
            var first = await CreateAutoCompletionScenarioAsync(isolated);
            var second = await CreateAutoCompletionScenarioAsync(isolated);
            var third = await CreateAutoCompletionScenarioAsync(isolated);
            var fail = true;
            var services = new ServiceCollection();
            services.AddScoped(_ => isolated.Context());
            services.AddScoped<IApplicationRepository, ApplicationRepository>();
            services.AddScoped<IJobRepository, JobRepository>();
            services.AddScoped<IJobSeekerCvRepository, JobSeekerCvRepository>();
            services.AddScoped<IUnitOfWork>(provider =>
            {
                var context = provider.GetRequiredService<CampusJobDbContext>();
                return new SelectedCompletionFailureUow(new EfUnitOfWork(context), context, () => fail ? first.Id : -1);
            });
            services.AddSingleton<IClock>(new AutoCompletionClock(first.Due));
            services.AddScoped<ExpireOverdueJobsHandler>();
            services.AddScoped<GetAutoCompletionCandidatesHandler>();
            services.AddScoped<AutoCompleteOverdueApplicationsHandler>();
            services.AddScoped<SendPostJobReviewRemindersHandler>();
            await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            using var worker = new JobExpirationWorker(provider.GetRequiredService<IServiceScopeFactory>(),
                NullLogger<JobExpirationWorker>.Instance, Options.Create(new ApplicationAutoCompletionOptions { Enabled = true, BatchSize = 2 }));
            await worker.RunOnceAsync();
            await worker.RunOnceAsync();
            await worker.RunOnceAsync();
            await AssertConfirmedWithoutOutcomeAsync(first, isolated);
            await AssertAutoCompletedAsync(second, isolated, expectReminder: true);
            await AssertAutoCompletedAsync(third, isolated, expectReminder: true);
            fail = false;
            await worker.RunOnceAsync();
            await worker.RunOnceAsync();
            await AssertAutoCompletedAsync(first, isolated, expectReminder: true);
            await AssertAutoCompletedAsync(second, isolated, expectReminder: true);
            await AssertAutoCompletedAsync(third, isolated, expectReminder: true);
        }
        finally { await isolated.DisposeAsync(); }
    }

    private AutoCompleteOverdueApplicationsHandler AutoComplete(CampusJobDbContext context, AutoCompletionScenario data,
        IUnitOfWork? uow = null, IJobSeekerCvRepository? cv = null, DateTime? now = null) =>
        new(new ApplicationRepository(context), cv ?? new JobSeekerCvRepository(context), uow ?? new EfUnitOfWork(context),
            new AutoCompletionClock(now ?? data.Due));

    private Task RecruiterOutcomeAsync(CampusJobDbContext context, AutoCompletionScenario data, string recruiterId,
        bool noShow, IUnitOfWork uow, CancellationToken token) => noShow
        ? new ReportCandidateNoShowHandler(new Actor(recruiterId), new JobRepository(context), new ApplicationRepository(context), uow)
            .HandleAsync(new ReportCandidateNoShowCommand("Did not attend", data.Source.JobId, data.Id), token)
        : new ConfirmJobCompletionHandler(new Actor(recruiterId), new JobRepository(context), new ApplicationRepository(context), uow)
            .HandleAsync(new(data.Source.JobId, data.Id), token);

    private async Task<AutoCompletionScenario> CreateAutoCompletionScenarioAsync(ApplicationMySqlTestDatabase? fixture = null, int daysAgo = 4)
    {
        var target = fixture ?? database;
        var scenario = await target.SeedAsync();
        await using var context = target.Context();
        var id = (await Apply(context, scenario).HandleAsync(new(scenario.FirstShift, AttachCurrentCv: true))).Value;
        var shift = (await context.JobTimeSlots.FindAsync(scenario.FirstShift))!;
        // Keep default shifts at -4 days so Due (+72h) is in the past for review reminders; race tests pass daysAgo: 2 to stay inside Recruiter's 72h grace window.
        shift.WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(-daysAgo);
        var application = (await context.Applications.FindAsync(id))!;
        application.MoveToTestStatus(ApplicationStatus.Confirmed);
        application.AppliedAtUtc = VietnamTimeHelper.GetShiftStartUtc(shift).AddDays(-1);
        application.ConfirmedAtUtc = application.AppliedAtUtc.AddHours(1);
        application.UpdatedAtUtc = application.ConfirmedAtUtc.Value;
        application.StatusReason = "OFFER_CONFIRMED";
        var initialHistory = await context.ApplicationStatusHistories.SingleAsync(item => item.ApplicationId == id);
        initialHistory.CreatedAtUtc = application.AppliedAtUtc;
        await context.SaveChangesAsync();
        return new(scenario, id, VietnamTimeHelper.GetShiftEndUtc(shift).Add(ApplicationAutoCompletionPolicy.GracePeriod));
    }

    private async Task AssertConfirmedWithoutOutcomeAsync(AutoCompletionScenario data, ApplicationMySqlTestDatabase? fixture = null)
    {
        await using var read = (fixture ?? database).Context();
        var application = (await read.Applications.FindAsync(data.Id))!;
        Assert.Equal(ApplicationStatus.Confirmed, application.Status);
        Assert.Equal("OFFER_CONFIRMED", application.StatusReason);
        Assert.Null(application.CompletedAtUtc);
        Assert.Equal(data.Source.OriginalCv, application.CvSnapshotUrl);
        Assert.Equal(1, await read.ApplicationStatusHistories.CountAsync(item => item.ApplicationId == data.Id));
        Assert.False(await read.NotificationOutboxes.AnyAsync(item => item.ApplicationId == data.Id));
        Assert.False(await read.Notifications.AnyAsync(item => item.UserId == data.Source.Owner));
    }

    private async Task AssertAutoCompletedAsync(AutoCompletionScenario data, ApplicationMySqlTestDatabase? fixture = null, bool expectReminder = false)
    {
        await using var read = (fixture ?? database).Context();
        var application = (await read.Applications.FindAsync(data.Id))!;
        Assert.Equal(ApplicationStatus.Completed, application.Status);
        Assert.Equal(data.Due, application.CompletedAtUtc);
        Assert.Equal(data.Due, application.UpdatedAtUtc);
        Assert.Equal("AUTO_COMPLETED_AFTER_72H", application.StatusReason);
        Assert.Equal(data.Source.OriginalCv, application.CvSnapshotUrl);
        Assert.Equal(data.Source.OriginalCv, (await read.JobSeekerCvs.SingleAsync(item => item.JobSeekerId == data.Source.Owner)).FileUrl);
        var history = await read.ApplicationStatusHistories.Where(item => item.ApplicationId == data.Id).OrderBy(item => item.Id).ToArrayAsync();
        Assert.Equal(2, history.Length);
        Assert.Null(history[1].ActorUserId);
        Assert.Equal("CONFIRMED", history[1].OldStatus);
        Assert.Equal("COMPLETED", history[1].NewStatus);
        Assert.Equal("AUTO_COMPLETED_AFTER_72H", history[1].ReasonCode);
        Assert.Equal(data.Due, history[1].CreatedAtUtc);
        var outboxes = await read.NotificationOutboxes.Where(item => item.ApplicationId == data.Id).ToArrayAsync();
        Assert.Equal(expectReminder ? 2 : 1, outboxes.Length);
        var outbox = Assert.Single(outboxes, item => item.EventType == "APPLICATION_COMPLETED");
        Assert.Equal($"APP_STATUS:{data.Id}:COMPLETED", outbox.EventKey);
        Assert.Equal(data.Source.Owner, outbox.RecipientUserId);
        Assert.Equal(NotificationOutboxDeliveryStatus.Pending, outbox.DeliveryStatus);
        Assert.Equal(data.Due, outbox.CreatedAtUtc);
        using var payload = JsonDocument.Parse(outbox.Payload);
        Assert.True(payload.RootElement.GetProperty("autoCompleted").GetBoolean());
        Assert.Equal(expectReminder ? 1 : 0, outboxes.Count(item => item.EventType == "POST_JOB_REVIEW_REMINDER"));
        var notification = await read.Notifications.SingleAsync(item => item.UserId == data.Source.Owner);
        Assert.Equal("Ca làm đã được tự động hoàn thành", notification.Title);
        var slot = (await read.JobTimeSlots.FindAsync(data.Source.FirstShift))!;
        var job = (await read.Jobs.FindAsync(data.Source.JobId))!;
        Assert.Contains($"ngày {slot.WorkDate:dd/MM/yyyy}", notification.Content);
        Assert.Contains(job.Title, notification.Content);
        Assert.Contains("sau 72 giờ kể từ khi kết thúc ca", notification.Content);
        Assert.Equal(notification.Title, outbox.Title); Assert.Equal(notification.Content, outbox.Content);
        var realtime = CampusJob.Application.Features.Notifications.NotificationOutboxEvent.ToRealtimeEvent(outbox);
        Assert.Equal(notification.Title, realtime.Title); Assert.Equal(notification.Content, realtime.Message);
        var email = NotificationOutboxMessageFormatter.BuildHtmlEmail("bạn", realtime.Title, realtime.Message, outbox.EventType);
        Assert.Contains(notification.Content, System.Net.WebUtility.HtmlDecode(email));
        Assert.Equal(1, await read.AiScreeningTasks.CountAsync(item => item.ApplicationId == data.Id));
        Assert.Equal(1, (await read.JobTimeSlots.FindAsync(data.Source.FirstShift))!.Vacancies);
    }

    private sealed record AutoCompletionScenario(ApplicationScenario Source, long Id, DateTime Due);
    private sealed class AutoCompletionClock(DateTime now) : IClock { public DateTime UtcNow => now; }
    private sealed class SelectedCompletionFailureUow(IUnitOfWork inner, CampusJobDbContext context, Func<long> failedId) : IUnitOfWork
    {
        public Task BeginTransactionAsync(CancellationToken token) => inner.BeginTransactionAsync(token);
        public Task<int> SaveChangesAsync(CancellationToken token) => inner.SaveChangesAsync(token);
        public Task RollbackTransactionAsync(CancellationToken token) => inner.RollbackTransactionAsync(token);
        public async Task CommitTransactionAsync(CancellationToken token)
        {
            if (context.Applications.Local.Any(item => item.Id == failedId() && item.Status == ApplicationStatus.Completed))
            {
                await inner.SaveChangesAsync(token);
                throw new InjectedSaveFailure();
            }
            await inner.CommitTransactionAsync(token);
        }
    }
}
