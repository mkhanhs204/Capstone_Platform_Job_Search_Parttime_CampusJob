using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.DeletePortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.UploadPortfolioMedia;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Integration.Tests;

public class PortfolioMySqlConcurrencyTests(ApplicationMySqlTestDatabase database) : IClassFixture<ApplicationMySqlTestDatabase>
{
    [Fact]
    public async Task MutationReadRequiresTransactionBeforeConnectingToDatabase()
    {
        var options = new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=127.0.0.1;Database=unused;Uid=unused;Pwd=unused;", new MySqlServerVersion(new Version(8, 0, 21)),
                mysql => mysql.UseNetTopologySuite()).Options;
        await using var context = new CampusJobDbContext(options);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new JobSeekerPortfolioMediaRepository(context).GetForUpdateAsync("owner"));
    }

    [ApplicationMySqlFact]
    public async Task ConcurrentAddsToEmptyPortfolioKeepAllItemsWithDistinctContiguousOrder()
    {
        var scenario = await database.SeedAsync();
        using var timeout = Timeout();
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(async index =>
        {
            await using var context = database.Context();
            return (await Link(context, scenario.Owner).HandleAsync(new($"https://example.test/{index}", null), timeout.Token)).Value;
        }));
        Assert.Equal(Enumerable.Range(0, 8), results.Select(item => item.DisplayOrder).Order());
        await using var verify = database.Context();
        var rows = await verify.JobSeekerPortfolioMedia.Where(item => item.JobSeekerId == scenario.Owner).ToArrayAsync(timeout.Token);
        Assert.Equal(8, rows.Length);
        Assert.Equal(Enumerable.Range(0, 8), rows.Select(item => item.DisplayOrder).Order());
        Assert.Equal(8, rows.Select(item => item.MediaUrl).Distinct().Count());
        Assert.Equal(scenario.OriginalCv, (await verify.JobSeekerCvs.SingleAsync(item => item.JobSeekerId == scenario.Owner, timeout.Token)).FileUrl);
    }

    [ApplicationMySqlFact]
    public async Task UploadAndAddLinkShareOwnerLockAndUploadDoesNotHoldDatabaseTransaction()
    {
        var scenario = await database.SeedAsync();
        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext));
        var storage = new Storage { OnUpload = () => Assert.Null(firstContext.Database.CurrentTransaction) };
        using var timeout = Timeout();
        using var file = new MemoryStream([1, 2, 3]);
        var first = Upload(firstContext, scenario.Owner, storage, gate).HandleAsync(File(file), timeout.Token);
        await WaitForFlushAsync(first, gate, timeout.Token);
        var second = Link(secondContext, scenario.Owner).HandleAsync(new("https://example.test/link", null), timeout.Token);
        try { await database.WaitForRowLockAsync(secondContext, timeout.Token); }
        finally { gate.Release.TrySetResult(); await Task.WhenAll(first, second); }
        Assert.Equal(0, (await first).Value.DisplayOrder);
        Assert.Equal(1, (await second).Value.DisplayOrder);
        Assert.Empty(storage.Deleted);
        await AssertOrderAsync(scenario.Owner, 2);
    }

    [ApplicationMySqlFact]
    public async Task StaleReorderReReadsMembershipAfterConcurrentAddOrDeleteIncludingTrackedPreflight()
    {
        foreach (var delete in new[] { false, true })
        {
            var scenario = await database.SeedAsync();
            var ids = await SeedItemsAsync(scenario.Owner);
            await using var firstContext = database.Context();
            await using var secondContext = database.Context();
            // Deliberately materialize stale navigation before the other writer changes membership.
            await secondContext.JobSeekers.Include(item => item.JobSeekerPortfolioMedia).SingleAsync(item => item.Id == scenario.Owner);
            var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext));
            using var timeout = Timeout();
            Task first = delete
                ? Delete(firstContext, scenario.Owner, new Storage(), gate).HandleAsync(new(ids[0]), timeout.Token)
                : Link(firstContext, scenario.Owner, gate).HandleAsync(new("https://example.test/new", null), timeout.Token);
            await WaitForFlushAsync(first, gate, timeout.Token);
            var second = Record.ExceptionAsync(() => Reorder(secondContext, scenario.Owner)
                .HandleAsync(new(ids.Reverse().ToArray()), timeout.Token));
            try { await database.WaitForRowLockAsync(secondContext, timeout.Token); }
            finally { gate.Release.TrySetResult(); await Task.WhenAll(first, second); }
            Assert.Same(ErrorCode.PortfolioReorderSetMismatch, Assert.IsType<AppException>(await second).ErrorCode);
            Assert.Null(secondContext.Database.CurrentTransaction);
            await AssertOrderAsync(scenario.Owner, delete ? 1 : 3);
            await using var verify = database.Context();
            Assert.Equal(!delete, await verify.JobSeekerPortfolioMedia.AnyAsync(item => item.Id == ids[0]));
        }
    }

    [ApplicationMySqlFact]
    public async Task ConcurrentDeletesRemoveFileOnlyOnceAfterCommitAndKeepOtherOwnersItems()
    {
        var scenario = await database.SeedAsync();
        var other = await database.SeedAsync();
        var ids = await SeedItemsAsync(scenario.Owner);
        await SeedItemsAsync(other.Owner);
        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(firstContext));
        var storage = new Storage { OnDelete = () => Assert.Null(firstContext.Database.CurrentTransaction) };
        using var timeout = Timeout();
        var first = Delete(firstContext, scenario.Owner, storage, gate).HandleAsync(new(ids[0]), timeout.Token);
        await WaitForFlushAsync(first, gate, timeout.Token);
        var secondStorage = new Storage();
        var second = Record.ExceptionAsync(() => Delete(secondContext, scenario.Owner, secondStorage)
            .HandleAsync(new(ids[0]), timeout.Token));
        try { await database.WaitForRowLockAsync(secondContext, timeout.Token); }
        finally { gate.Release.TrySetResult(); await Task.WhenAll(first, second); }
        Assert.Same(ErrorCode.PortfolioMediaNotFound, Assert.IsType<AppException>(await second).ErrorCode);
        Assert.Single(storage.Deleted);
        Assert.Empty(secondStorage.Deleted);
        await AssertOrderAsync(scenario.Owner, 1);
        await AssertOrderAsync(other.Owner, 2);
    }

    [ApplicationMySqlFact]
    public async Task FailureAfterSqlFlushRollsBackUploadAndDeletesOnlyUncommittedAsset()
    {
        var scenario = await database.SeedAsync();
        await SeedItemsAsync(scenario.Owner);
        await using var context = database.Context();
        var gate = new GateUnitOfWork(new EfUnitOfWork(context)) { Pause = false, FailAfterFlush = true };
        var storage = new Storage();
        using var file = new MemoryStream([1]);
        await Assert.ThrowsAsync<InjectedSaveFailure>(() => Upload(context, scenario.Owner, storage, gate).HandleAsync(File(file)));
        Assert.Null(context.Database.CurrentTransaction);
        Assert.Equal([storage.UploadedUrl], storage.Deleted);
        await AssertOrderAsync(scenario.Owner, 2);
    }

    private async Task<long[]> SeedItemsAsync(string owner)
    {
        await using var context = database.Context();
        var rows = new[] { PortfolioMediaType.Image, PortfolioMediaType.Link }.Select((type, index) => new JobSeekerPortfolioMedia
        {
            JobSeekerId = owner, MediaType = type, MediaUrl = $"https://example.test/{owner}/{index}", DisplayOrder = index
        }).ToArray();
        context.JobSeekerPortfolioMedia.AddRange(rows);
        await context.SaveChangesAsync();
        return rows.Select(item => item.Id).ToArray();
    }

    private async Task AssertOrderAsync(string owner, int count)
    {
        await using var verify = database.Context();
        var order = await verify.JobSeekerPortfolioMedia.Where(item => item.JobSeekerId == owner)
            .OrderBy(item => item.DisplayOrder).Select(item => item.DisplayOrder).ToArrayAsync();
        Assert.Equal(Enumerable.Range(0, count), order);
    }

    private static async Task WaitForFlushAsync(Task operation, GateUnitOfWork gate, CancellationToken token)
    {
        await Task.WhenAny(operation, gate.Flushed.Task).WaitAsync(token);
        if (operation.IsCompleted) await operation;
        await gate.Flushed.Task.WaitAsync(token);
    }

    private static CancellationTokenSource Timeout() => new(TimeSpan.FromSeconds(25));
    private static UploadPortfolioMediaCommand File(Stream stream) => new(stream, "proof.jpg", "image/jpeg", stream.Length, PortfolioMediaType.Image, null);
    private static AddPortfolioLinkHandler Link(CampusJobDbContext context, string owner, IUnitOfWork? unit = null) =>
        new(new Actor(owner), new JobSeekerPortfolioMediaRepository(context), unit ?? new EfUnitOfWork(context), new());
    private static ReorderPortfolioMediaHandler Reorder(CampusJobDbContext context, string owner) =>
        new(new Actor(owner), new JobSeekerPortfolioMediaRepository(context), new EfUnitOfWork(context), new());
    private static DeletePortfolioMediaHandler Delete(CampusJobDbContext context, string owner, IFileStorage storage, IUnitOfWork? unit = null) =>
        new(new Actor(owner), new JobSeekerPortfolioMediaRepository(context), storage, unit ?? new EfUnitOfWork(context), new(), NullLogger<DeletePortfolioMediaHandler>.Instance);
    private static UploadPortfolioMediaHandler Upload(CampusJobDbContext context, string owner, IFileStorage storage, IUnitOfWork unit) =>
        new(new Actor(owner), new JobSeekerPortfolioMediaRepository(context), storage, unit, new(), NullLogger<UploadPortfolioMediaHandler>.Instance);
    private sealed record Actor(string UserId) : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public string? Email => null;
        public string? Role => "JOBSEEKER";
    }
    private sealed class Storage : IFileStorage
    {
        public string UploadedUrl { get; } = "https://example.test/" + Guid.NewGuid().ToString("N") + ".jpg";
        public List<string> Deleted { get; } = [];
        public Action? OnUpload { get; init; }
        public Action? OnDelete { get; init; }
        public Task<string> UploadFileAsync(Stream file, string name, string contentType, CancellationToken token = default)
        { OnUpload?.Invoke(); return Task.FromResult(UploadedUrl); }
        public Task DeleteFileAsync(string url, CancellationToken token = default)
        { OnDelete?.Invoke(); Deleted.Add(url); return Task.CompletedTask; }
    }
    private sealed class InjectedSaveFailure : Exception { }
    private sealed class GateUnitOfWork(IUnitOfWork inner) : IUnitOfWork
    {
        public bool Pause { get; init; } = true;
        public bool FailAfterFlush { get; init; }
        public TaskCompletionSource Flushed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task BeginTransactionAsync(CancellationToken token = default) => inner.BeginTransactionAsync(token);
        public Task BeginReadCommittedTransactionAsync(CancellationToken token = default) => inner.BeginReadCommittedTransactionAsync(token);
        public async Task<int> SaveChangesAsync(CancellationToken token = default)
        {
            var count = await inner.SaveChangesAsync(token);
            Flushed.TrySetResult();
            if (Pause) await Release.Task.WaitAsync(token);
            if (FailAfterFlush) throw new InjectedSaveFailure();
            return count;
        }
        public Task CommitTransactionAsync(CancellationToken token = default) => inner.CommitTransactionAsync(token);
        public Task RollbackTransactionAsync(CancellationToken token = default) => inner.RollbackTransactionAsync(token);
    }
}
