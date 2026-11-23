using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Account.Commands.UploadAvatar;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Integration.Tests;

public class AvatarMySqlTests(ApplicationMySqlTestDatabase database) : IClassFixture<ApplicationMySqlTestDatabase>
{
    [ApplicationMySqlFact]
    public async Task ConcurrentAvatarReplacementsRefreshTheTrackedPreflightAndDeleteOnlySupersededAssets()
    {
        var owner = await database.SeedAsync();
        var old = Url(owner.Owner);
        await using (var seed = database.Context()) { (await seed.Users.FindAsync(owner.Owner))!.AvatarUrl = old; await seed.SaveChangesAsync(); }
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstStorage = new Storage(database);
        var delayedStorage = new Storage(database) { Upload = async () => { waiting.TrySetResult(); await release.Task; } };
        await using var delayedContext = database.Context();
        using var delayedFile = File();
        var delayed = Handler(delayedContext, owner.Owner, delayedStorage).HandleAsync(new(delayedFile, "b.png", "image/png", 3));
        try
        {
            await waiting.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await using var firstContext = database.Context();
            using var file = File();
            await Handler(firstContext, owner.Owner, firstStorage).HandleAsync(new(file, "a.png", "image/png", 3)).WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally { release.TrySetResult(); }
        await delayed.WaitAsync(TimeSpan.FromSeconds(5));
        await using var read = database.Context();
        Assert.Equal(delayedStorage.Uploaded, (await read.Users.FindAsync(owner.Owner))!.AvatarUrl);
        Assert.Equal(new[] { old }, firstStorage.Deleted);
        Assert.Equal(new[] { firstStorage.Uploaded }, delayedStorage.Deleted);
    }

    [ApplicationMySqlFact]
    public async Task AvatarSqlSaveFailureRollsBackTheOldUrlAndRemovesOnlyTheNewResource()
    {
        var owner = await database.SeedAsync();
        var old = Url(owner.Owner);
        await using (var seed = database.Context()) { (await seed.Users.FindAsync(owner.Owner))!.AvatarUrl = old; await seed.SaveChangesAsync(); }
        await using var context = database.Context();
        var storage = new Storage(database);
        using var file = File();
        await Assert.ThrowsAsync<InjectedFailure>(() => Handler(context, owner.Owner, storage,
            new FaultUnitOfWork(new EfUnitOfWork(context), afterCommit: false)).HandleAsync(new(file, "a.png", "image/png", 3)));
        await using var read = database.Context();
        Assert.Equal(old, (await read.Users.FindAsync(owner.Owner))!.AvatarUrl);
        Assert.Equal(new[] { storage.Uploaded }, storage.Deleted);
    }

    [ApplicationMySqlFact]
    public async Task LostCommitAcknowledgementRetainsTheNewAvatarThatTheDatabaseAlreadyReferences()
    {
        var owner = await database.SeedAsync();
        await using var context = database.Context();
        var storage = new Storage(database);
        using var file = File();
        await Assert.ThrowsAsync<InjectedFailure>(() => Handler(context, owner.Owner, storage,
            new FaultUnitOfWork(new EfUnitOfWork(context), afterCommit: true)).HandleAsync(new(file, "a.png", "image/png", 3)));
        await using var read = database.Context();
        Assert.Equal(storage.Uploaded, (await read.Users.FindAsync(owner.Owner))!.AvatarUrl);
        Assert.Empty(storage.Deleted);
    }

    private static UploadAvatarHandler Handler(CampusJobDbContext context, string owner, Storage storage, IUnitOfWork? uow = null)
        => new(new UserRepository(context), storage, uow ?? new EfUnitOfWork(context), new Actor(owner));
    private static string Url(string owner) => $"https://res.cloudinary.com/test-cloud/image/upload/users/{owner}/avatar/{Guid.NewGuid():N}.png";
    private static MemoryStream File() => new([1, 2, 3]);
    private sealed record Actor(string UserId) : ICurrentUser
    { public string? Email => null; public string? Role => "JOBSEEKER"; public bool IsAuthenticated => true; }
    private sealed class Storage(ApplicationMySqlTestDatabase database) : IFileStorage
    {
        public Func<Task>? Upload;
        public string? Uploaded;
        public List<string> Deleted = [];
        public async Task<string> UploadFileAsync(Stream file, string fileName, string contentType, CancellationToken token = default)
        { if (Upload is not null) await Upload(); return Uploaded = "https://res.cloudinary.com/test-cloud/image/upload/" + fileName; }
        public async Task DeleteFileAsync(string url, CancellationToken token = default)
        {
            // Every cleanup must happen after rollback/commit and must not delete any live avatar.
            await using var check = database.Context();
            Assert.False(await check.Users.AnyAsync(u => u.AvatarUrl == url, token));
            Deleted.Add(url);
        }
    }
    private sealed class InjectedFailure : Exception;
    private sealed class FaultUnitOfWork(IUnitOfWork inner, bool afterCommit) : IUnitOfWork
    {
        public Task BeginTransactionAsync(CancellationToken token = default) => inner.BeginTransactionAsync(token);
        public async Task<int> SaveChangesAsync(CancellationToken token = default)
        { var count = await inner.SaveChangesAsync(token); if (!afterCommit) throw new InjectedFailure(); return count; }
        public async Task CommitTransactionAsync(CancellationToken token = default)
        { await inner.CommitTransactionAsync(token); throw new InjectedFailure(); }
        public Task RollbackTransactionAsync(CancellationToken token = default) => inner.RollbackTransactionAsync(token);
    }
}
