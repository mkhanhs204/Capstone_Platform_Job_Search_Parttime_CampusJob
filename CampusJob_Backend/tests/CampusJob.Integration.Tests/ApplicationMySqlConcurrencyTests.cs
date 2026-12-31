using System.Collections.Concurrent;
using System.Text;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Applications.Commands.ApplyForShift;
using CampusJob.Application.Features.Applications.Queries.GetApplicationCvAccess;
using CampusJob.Application.Features.Applications.Queries.GetApplicationDetail;
using CampusJob.Application.Features.JobSeekers.Commands.DeleteCv;
using CampusJob.Application.Features.JobSeekers.Commands.UploadCv;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Integrations.Cloudinary;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MySqlConnector;
using JobApplication = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public partial class ApplicationMySqlConcurrencyTests(ApplicationMySqlTestDatabase database) : IClassFixture<ApplicationMySqlTestDatabase>
{
    private readonly TestStorage _storage = new();

    [ApplicationMySqlFact]
    public async Task ConcurrentSameShift_WaitsForOwnerLockThenRejectsDuplicate()
    {
        var scenario = await database.SeedAsync();
        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext)) { Pause = true };
        var secondCv = new SignallingCvRepository(new JobSeekerCvRepository(secondContext));
        using var timeout = Timeout();
        var first = Apply(firstContext, scenario, gate).HandleAsync(new(scenario.FirstShift, AttachCurrentCv: true, AiScreeningConsent: true), timeout.Token);
        await WaitFlushedAsync(first, gate, timeout.Token);
        var second = Apply(secondContext, scenario, cv: secondCv).HandleAsync(new(scenario.FirstShift, AttachCurrentCv: true, AiScreeningConsent: true), timeout.Token);
        await AssertBlockedAndReleaseAsync(secondContext, secondCv, gate, first, second, timeout.Token);
        Assert.True((await first).IsSuccess);
        var error = await Assert.ThrowsAsync<AppException>(() => second);
        Assert.Same(ErrorCode.ApplicationAlreadyExists, error.ErrorCode);
        await AssertGraphAsync(scenario, 1);
    }

    [ApplicationMySqlFact]
    public async Task ConcurrentDifferentShiftsOfSameJob_BothCreatePendingApplications()
    {
        var scenario = await database.SeedAsync();
        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext)) { Pause = true };
        var secondCv = new SignallingCvRepository(new JobSeekerCvRepository(secondContext));
        using var timeout = Timeout();
        var first = Apply(firstContext, scenario, gate).HandleAsync(new(scenario.FirstShift, AiScreeningConsent: true), timeout.Token);
        await WaitFlushedAsync(first, gate, timeout.Token);
        var second = Apply(secondContext, scenario, cv: secondCv).HandleAsync(new(scenario.OverlappingShift, AiScreeningConsent: true), timeout.Token);
        await AssertBlockedAndReleaseAsync(secondContext, secondCv, gate, first, second, timeout.Token);
        Assert.NotEqual((await first).Value, (await second).Value);
        await AssertGraphAsync(scenario, 2);
    }

    [ApplicationMySqlFact]
    public async Task UploadBeforeApply_SnapshotUsesNewCurrentCv()
    {
        var scenario = await database.SeedAsync();
        await using var uploadContext = database.Context();
        await using var applyContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(uploadContext)) { Pause = true };
        var cv = new SignallingCvRepository(new JobSeekerCvRepository(applyContext));
        using var timeout = Timeout();
        using var pdf = Pdf();
        var upload = Upload(uploadContext, scenario, gate).HandleAsync(Command(pdf), timeout.Token);
        await WaitFlushedAsync(upload, gate, timeout.Token);
        var apply = Apply(applyContext, scenario, cv: cv).HandleAsync(new(scenario.FirstShift, AttachCurrentCv: true, AiScreeningConsent: true), timeout.Token);
        await AssertBlockedAndReleaseAsync(applyContext, cv, gate, upload, apply, timeout.Token);
        Assert.True((await apply).IsSuccess);
        Assert.True((await upload).IsSuccess);
        var reference = Assert.Single(_storage.Uploaded);
        await AssertSnapshotAsync(scenario, reference, currentCv: reference);
    }

    [ApplicationMySqlFact]
    public async Task ApplyBeforeUpload_SnapshotKeepsOldCvWhileCurrentChanges()
    {
        var scenario = await database.SeedAsync();
        await using var applyContext = database.Context();
        await using var uploadContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(applyContext)) { Pause = true };
        var cv = new SignallingCvRepository(new JobSeekerCvRepository(uploadContext));
        using var timeout = Timeout();
        using var pdf = Pdf();
        var apply = Apply(applyContext, scenario, gate).HandleAsync(new(scenario.FirstShift, AttachCurrentCv: true, AiScreeningConsent: true), timeout.Token);
        await WaitFlushedAsync(apply, gate, timeout.Token);
        var upload = Upload(uploadContext, scenario, cv: cv).HandleAsync(Command(pdf), timeout.Token);
        await AssertBlockedAndReleaseAsync(uploadContext, cv, gate, apply, upload, timeout.Token);
        Assert.True((await apply).IsSuccess);
        Assert.True((await upload).IsSuccess);
        await AssertSnapshotAsync(scenario, scenario.OriginalCv, Assert.Single(_storage.Uploaded));
    }

    [ApplicationMySqlFact]
    public async Task DeleteBeforeApply_RejectsSelectedMissingCvWithoutAnyApplicationGraph()
    {
        var scenario = await database.SeedAsync();
        await using var deleteContext = database.Context();
        await using var applyContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(deleteContext)) { Pause = true };
        var cv = new SignallingCvRepository(new JobSeekerCvRepository(applyContext));
        using var timeout = Timeout();
        var delete = Delete(deleteContext, scenario, gate).HandleAsync(new(), timeout.Token);
        await WaitFlushedAsync(delete, gate, timeout.Token);
        var apply = Apply(applyContext, scenario, cv: cv).HandleAsync(new(scenario.FirstShift, AttachCurrentCv: true, AiScreeningConsent: true), timeout.Token);
        await AssertBlockedAndReleaseAsync(applyContext, cv, gate, delete, apply, timeout.Token);
        Assert.True((await delete).IsSuccess);
        var error = await Assert.ThrowsAsync<AppException>(() => apply);
        Assert.Same(ErrorCode.CvNotFound, error.ErrorCode);
        await AssertGraphAsync(scenario, 0);
        await using var check = database.Context();
        Assert.False(await check.JobSeekerCvs.AnyAsync(item => item.JobSeekerId == scenario.Owner));
    }

    [ApplicationMySqlFact]
    public async Task ApplyBeforeDelete_PreservesSnapshotAndProtectedAccess()
    {
        var scenario = await database.SeedAsync();
        await using var applyContext = database.Context();
        await using var deleteContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(applyContext)) { Pause = true };
        var cv = new SignallingCvRepository(new JobSeekerCvRepository(deleteContext));
        using var timeout = Timeout();
        var apply = Apply(applyContext, scenario, gate).HandleAsync(new(scenario.FirstShift, AttachCurrentCv: true, AiScreeningConsent: true), timeout.Token);
        await WaitFlushedAsync(apply, gate, timeout.Token);
        var delete = Delete(deleteContext, scenario, cv: cv).HandleAsync(new(), timeout.Token);
        await AssertBlockedAndReleaseAsync(deleteContext, cv, gate, apply, delete, timeout.Token);
        Assert.True((await delete).IsSuccess);
        await AssertSnapshotAsync(scenario, scenario.OriginalCv, currentCv: null);
        await using var check = database.Context();
        var access = await new GetApplicationCvAccessHandler(new Actor(scenario.Owner), new ApplicationRepository(check), _storage)
            .HandleAsync(new((await apply).Value));
        Assert.True(access.Value!.ExpiresAtUtc > ApplicationMySqlTestDatabase.Now);
        Assert.Contains("signature=", access.Value.AccessUrl);
        Assert.Empty(_storage.Deleted);
    }

    [ApplicationMySqlFact]
    public async Task FailureAfterSqlFlush_RollsBackApplicationHistoryAndAiTaskTogether()
    {
        var scenario = await database.SeedAsync();
        await using var context = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(context)) { FailAfterFlush = true };
        await Assert.ThrowsAsync<InjectedSaveFailure>(() => Apply(context, scenario, gate)
            .HandleAsync(new(scenario.FirstShift, AttachCurrentCv: true, AiScreeningConsent: true)));
        Assert.True(gate.Flushed.Task.IsCompletedSuccessfully);
        await AssertGraphAsync(scenario, 0);
        await using var check = database.Context();
        Assert.Equal(scenario.OriginalCv, (await check.JobSeekerCvs.SingleAsync(item => item.JobSeekerId == scenario.Owner)).FileUrl);
        Assert.Empty(_storage.Deleted);
    }

    [ApplicationMySqlFact]
    public async Task FailedFirstApplication_ReleasesLockSoWaitingRequestCanCreateItsOwnGraph()
    {
        var scenario = await database.SeedAsync();
        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext)) { Pause = true, FailAfterFlush = true };
        var cv = new SignallingCvRepository(new JobSeekerCvRepository(secondContext));
        using var timeout = Timeout();
        var first = Apply(firstContext, scenario, gate).HandleAsync(new(scenario.FirstShift, AiScreeningConsent: true), timeout.Token);
        await WaitFlushedAsync(first, gate, timeout.Token);
        var second = Apply(secondContext, scenario, cv: cv).HandleAsync(new(scenario.FirstShift, AiScreeningConsent: true), timeout.Token);
        await AssertBlockedAndReleaseAsync(secondContext, cv, gate, first, second, timeout.Token);
        await Assert.ThrowsAsync<InjectedSaveFailure>(() => first);
        Assert.True((await second).IsSuccess);
        await AssertGraphAsync(scenario, 1);
    }

    [ApplicationMySqlFact]
    public async Task CancellationWhileWaiting_DoesNotLeavePartialGraphOrLeakedLock()
    {
        var scenario = await database.SeedAsync();
        await using var firstContext = database.Context();
        await using var waitingContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext)) { Pause = true };
        var cv = new SignallingCvRepository(new JobSeekerCvRepository(waitingContext));
        using var timeout = Timeout();
        using var cancelled = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
        var first = Apply(firstContext, scenario, gate).HandleAsync(new(scenario.FirstShift, AiScreeningConsent: true), timeout.Token);
        await WaitFlushedAsync(first, gate, timeout.Token);
        var waiting = Apply(waitingContext, scenario, cv: cv).HandleAsync(new(scenario.OverlappingShift, AiScreeningConsent: true), cancelled.Token);
        try
        {
            await cv.Attempted.Task.WaitAsync(timeout.Token);
            await database.WaitForRowLockAsync(waitingContext, timeout.Token);
            cancelled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        }
        finally { gate.Release.TrySetResult(); await ObserveAsync(first, waiting); }
        Assert.True((await first).IsSuccess);
        await AssertGraphAsync(scenario, 1);
        await using var retryContext = database.Context();
        Assert.True((await Apply(retryContext, scenario).HandleAsync(new(scenario.OverlappingShift, AiScreeningConsent: true))).IsSuccess);
        await AssertGraphAsync(scenario, 2);
    }

    [ApplicationMySqlFact]
    public async Task UniqueShiftIndex_MapsReal1062ToApplicationConflict()
    {
        var scenario = await database.SeedAsync();
        await using (var first = database.Context()) await Apply(first, scenario).HandleAsync(new(scenario.FirstShift, AiScreeningConsent: true));
        await using var duplicate = database.Context();
        duplicate.Applications.Add(new JobApplication { JobSeekerId = scenario.Owner, JobId = scenario.JobId, JobTimeSlotId = scenario.FirstShift });
        var error = await Assert.ThrowsAsync<AppException>(() => new EfUnitOfWork(duplicate).SaveChangesAsync());
        Assert.Same(ErrorCode.ApplicationAlreadyExists, error.ErrorCode);
        await AssertGraphAsync(scenario, 1);
    }

    [ApplicationMySqlFact]
    public async Task UnrelatedUniqueCvIndex_IsNotMisclassifiedAsApplicationConflict()
    {
        var scenario = await database.SeedAsync();
        await using var context = database.Context();
        context.JobSeekerCvs.Add(new JobSeekerCv { JobSeekerId = scenario.Owner, FileUrl = scenario.OriginalCv });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => new EfUnitOfWork(context).SaveChangesAsync());
        Assert.Equal(1062, Assert.IsType<MySqlException>(error.InnerException).Number);
        await AssertGraphAsync(scenario, 0);
    }

    [ApplicationMySqlFact]
    public async Task ConfirmedOverlap_IsEnforcedByMySqlWhileAdjacentShiftRemainsEligible()
    {
        var scenario = await database.SeedAsync();
        await using (var seed = database.Context())
        {
            var application = new JobApplication { JobSeekerId = scenario.Owner, JobId = scenario.JobId, JobTimeSlotId = scenario.FirstShift };
            application.MoveToTestStatus(ApplicationStatus.Confirmed);
            seed.Applications.Add(application);
            await seed.SaveChangesAsync();
        }
        await using (var conflict = database.Context())
        {
            var error = await Assert.ThrowsAsync<AppException>(() => Apply(conflict, scenario).HandleAsync(new(scenario.OverlappingShift, AiScreeningConsent: true)));
            Assert.Same(ErrorCode.ApplicationConfirmedShiftConflict, error.ErrorCode);
        }
        await using var adjacent = database.Context();
        Assert.True((await Apply(adjacent, scenario).HandleAsync(new(scenario.AdjacentShift, AiScreeningConsent: true))).IsSuccess);
    }

    [ApplicationMySqlFact]
    public async Task PersistedGraph_RoundTripsThroughDetailsWithOptionalCv()
    {
        foreach (var attach in new[] { false, true })
        {
            var scenario = await database.SeedAsync();
            await using var context = database.Context();
            var result = await Apply(context, scenario).HandleAsync(new(scenario.FirstShift, "cover note", attach, AiScreeningConsent: true));
            await using var read = database.Context();
            var detail = (await new GetApplicationDetailHandler(
                    new ApplicationRepository(read), new Actor(scenario.Owner), new CandidateScoringSettingsRepository(read))
                .HandleAsync(new(result.Value))).Value!;
            Assert.Equal(attach, detail.HasCvSnapshot);
            Assert.Equal("cover note", detail.CoverNote);
            Assert.Equal(ApplicationStatus.Pending, detail.Status);
            Assert.Equal(AiScreeningTaskStatus.Pending, detail.AiScreeningStatus);
            Assert.Equal("PENDING", Assert.Single(detail.StatusHistory).NewStatus);
            Assert.Empty(read.ChangeTracker.Entries());
            await AssertGraphAsync(scenario, 1);
        }
    }

    [ApplicationMySqlFact]
    public async Task ChildForeignKeyFailure_InProductionCommitRollsBackParentAndReleasesLock()
    {
        var scenario = await database.SeedAsync();
        await using (var context = database.Context())
        {
            var uow = new GateUnitOfWork(new EfUnitOfWork(context))
            {
                DirectCommit = true,
                BeforeCommit = () => context.ChangeTracker.Entries<ApplicationStatusHistory>().Single().Entity.ActorUserId = "missing-user"
            };
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => Apply(context, scenario, uow)
                .HandleAsync(new(scenario.FirstShift, AttachCurrentCv: true, AiScreeningConsent: true)));
            Assert.Equal(1452, Assert.IsType<MySqlException>(error.InnerException).Number);
        }
        await AssertGraphAsync(scenario, 0);
        await using var retry = database.Context();
        Assert.True((await Apply(retry, scenario).HandleAsync(new(scenario.FirstShift, AiScreeningConsent: true))).IsSuccess);
        await AssertGraphAsync(scenario, 1);
    }

    [ApplicationMySqlFact]
    public async Task JobWithoutCriteria_CreatesApplicationAndHistoryWithoutAiTask()
    {
        var scenario = await database.SeedAsync();
        await using (var setup = database.Context())
        {
            setup.JobCandidateCriteria.RemoveRange(await setup.JobCandidateCriteria.Where(item => item.JobId == scenario.JobId).ToArrayAsync());
            await setup.SaveChangesAsync();
        }
        await using (var apply = database.Context()) await Apply(apply, scenario).HandleAsync(new(scenario.FirstShift, AiScreeningConsent: true));
        await using var check = database.Context();
        Assert.Equal(1, await check.Applications.CountAsync(item => item.JobSeekerId == scenario.Owner));
        Assert.Equal(1, await check.ApplicationStatusHistories.CountAsync(item => item.ActorUserId == scenario.Owner));
        Assert.Equal(0, await check.AiScreeningTasks.CountAsync(item => item.Application.JobSeekerId == scenario.Owner));
    }

    private ApplyForShiftHandler Apply(CampusJobDbContext context, ApplicationScenario scenario, IUnitOfWork? uow = null, IJobSeekerCvRepository? cv = null) =>
        new(new ApplicationRepository(context), new ShiftRepository(context), uow ?? new EfUnitOfWork(context), new(),
            new Actor(scenario.Owner), new UserRepository(context), cv ?? new JobSeekerCvRepository(context), _storage, new Clock(), jobs: new ApplicationRepository(context));
    private UploadCvHandler Upload(CampusJobDbContext context, ApplicationScenario scenario, IUnitOfWork? uow = null, IJobSeekerCvRepository? cv = null) =>
        new(new Actor(scenario.Owner), cv ?? new JobSeekerCvRepository(context), _storage, uow ?? new EfUnitOfWork(context),
            new Clock(), new(), NullLogger<UploadCvHandler>.Instance);
    private DeleteCvHandler Delete(CampusJobDbContext context, ApplicationScenario scenario, IUnitOfWork? uow = null, IJobSeekerCvRepository? cv = null) =>
        new(new Actor(scenario.Owner), cv ?? new JobSeekerCvRepository(context), uow ?? new EfUnitOfWork(context), NullLogger<DeleteCvHandler>.Instance);

    private async Task AssertGraphAsync(ApplicationScenario scenario, int expected)
    {
        await using var read = database.Context();
        var applications = await read.Applications.Where(item => item.JobSeekerId == scenario.Owner).ToArrayAsync();
        Assert.Equal(expected, applications.Length);
        Assert.All(applications, item => Assert.Equal(ApplicationStatus.Pending, item.Status));
        Assert.Equal(expected, await read.ApplicationStatusHistories.CountAsync(item => item.ActorUserId == scenario.Owner));
        Assert.Equal(expected, await read.AiScreeningTasks.CountAsync(item => item.Application.JobSeekerId == scenario.Owner));
    }
    private async Task AssertSnapshotAsync(ApplicationScenario scenario, string snapshot, string? currentCv)
    {
        await AssertGraphAsync(scenario, 1);
        await using var read = database.Context();
        Assert.Equal(snapshot, (await read.Applications.SingleAsync(item => item.JobSeekerId == scenario.Owner)).CvSnapshotUrl);
        Assert.Equal(currentCv, (await read.JobSeekerCvs.SingleOrDefaultAsync(item => item.JobSeekerId == scenario.Owner))?.FileUrl);
        Assert.Empty(_storage.Deleted);
    }
    private async Task AssertBlockedAndReleaseAsync(CampusJobDbContext waiting, SignallingCvRepository cv, GateUnitOfWork gate,
        Task first, Task second, CancellationToken token)
    {
        try
        {
            await cv.Attempted.Task.WaitAsync(token);
            await database.WaitForRowLockAsync(waiting, token);
            Assert.False(second.IsCompleted);
        }
        finally { gate.Release.TrySetResult(); await ObserveAsync(first, second); }
    }
    private static async Task WaitFlushedAsync(Task operation, GateUnitOfWork gate, CancellationToken token)
    {
        await Task.WhenAny(operation, gate.Flushed.Task).WaitAsync(token);
        if (operation.IsCompleted) await operation;
        await gate.Flushed.Task.WaitAsync(token);
    }
    private static Task ObserveAsync(params Task[] tasks) => Task.WhenAll(tasks.Select(task =>
        task.ContinueWith(completed => { _ = completed.Exception; }, TaskScheduler.Default))).WaitAsync(TimeSpan.FromSeconds(30));
    private static CancellationTokenSource Timeout() => new(TimeSpan.FromSeconds(25));
    private static MemoryStream Pdf() => new(Encoding.ASCII.GetBytes("%PDF-1.4\nintegration-test\n%%EOF"));
    private static UploadCvCommand Command(MemoryStream pdf) => new(pdf, "new.pdf", "application/pdf", pdf.Length);

    private sealed record Actor(string UserId) : ICurrentUser
    {
        public string? Email => null;
        public string? Role => "JOBSEEKER";
        public bool IsAuthenticated => true;
    }
    private sealed class Clock : IClock { public DateTime UtcNow => ApplicationMySqlTestDatabase.Now; }
    private sealed class InjectedSaveFailure : Exception { }
    private sealed class GateUnitOfWork(IUnitOfWork inner) : IUnitOfWork
    {
        private bool _visited;
        public bool Pause { get; init; }
        public bool FailAfterFlush { get; init; }
        public bool DirectCommit { get; init; }
        public Action? BeforeCommit { get; init; }
        public TaskCompletionSource Flushed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task BeginTransactionAsync(CancellationToken token) => inner.BeginTransactionAsync(token);
        public Task BeginReadCommittedTransactionAsync(CancellationToken token) => inner.BeginReadCommittedTransactionAsync(token);
        public async Task<int> SaveChangesAsync(CancellationToken token)
        {
            var rows = await inner.SaveChangesAsync(token);
            if (!_visited)
            {
                _visited = true;
                Flushed.TrySetResult();
                if (Pause) await Release.Task.WaitAsync(token);
                if (FailAfterFlush) throw new InjectedSaveFailure();
            }
            return rows;
        }
        public async Task CommitTransactionAsync(CancellationToken token)
        {
            BeforeCommit?.Invoke();
            if (!DirectCommit) await SaveChangesAsync(token);
            await inner.CommitTransactionAsync(token);
        }
        public Task RollbackTransactionAsync(CancellationToken token) => inner.RollbackTransactionAsync(token);
    }
    private sealed class SignallingCvRepository(IJobSeekerCvRepository inner) : IJobSeekerCvRepository
    {
        public TaskCompletionSource Attempted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<JobSeeker?> GetForReadAsync(string id, CancellationToken token) => inner.GetForReadAsync(id, token);
        public async Task<JobSeeker?> GetForUpdateAsync(string id, CancellationToken token)
        {
            var pending = inner.GetForUpdateAsync(id, token);
            Attempted.TrySetResult();
            return await pending;
        }
        public void Remove(JobSeekerCv cv) => inner.Remove(cv);
    }
    private sealed class TestStorage : IProtectedDocumentStorage
    {
        private readonly CloudinaryProtectedDocumentStorage _signer = new(Options.Create(new CloudinaryCvStorageOptions
        { CloudName = "test-cloud", ApiKey = "test-key", ApiSecret = "test-secret" }), new Clock());
        public ConcurrentBag<string> Uploaded { get; } = [];
        public ConcurrentBag<string> Deleted { get; } = [];
        public Task<string> UploadPdfAsync(Stream content, string ownerId, CancellationToken token)
        {
            var reference = ApplicationMySqlTestDatabase.Reference(ownerId);
            Uploaded.Add(reference);
            return Task.FromResult(reference);
        }
        public Task DeleteUncommittedAsync(string reference, string ownerId, CancellationToken token) { Deleted.Add(reference); return Task.CompletedTask; }
        public Task<ProtectedDocumentAccess> CreateReadAccessAsync(string reference, string ownerId, bool download, CancellationToken token) =>
            _signer.CreateReadAccessAsync(reference, ownerId, download, token);
    }
}
