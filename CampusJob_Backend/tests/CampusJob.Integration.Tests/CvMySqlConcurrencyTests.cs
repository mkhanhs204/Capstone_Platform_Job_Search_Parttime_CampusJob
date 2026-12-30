using System.Text;
using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.Commands.DeleteCv;
using CampusJob.Application.Features.JobSeekers.Commands.UploadCv;
using CampusJob.Domain.Entities;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MySqlConnector;

namespace CampusJob.Integration.Tests;

// Opt-in tests: create and drop a uniquely named disposable database, never the configured application database.
public class CvMySqlConcurrencyTests
{
    [CvMySqlFact]
    public async Task ConcurrentFirstUploads_ShouldSerializeAndKeepExactlyOneCurrentCv()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var firstRepository = new SignallingRepository(new JobSeekerCvRepository(firstContext));
        var secondRepository = new SignallingRepository(new JobSeekerCvRepository(secondContext));
        var storage = new TestStorage();
        var firstUow = new TestUnitOfWork(new EfUnitOfWork(firstContext)) { PauseSave = true };
        var secondUow = new TestUnitOfWork(new EfUnitOfWork(secondContext));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var firstFile = File();
        using var secondFile = File();
        var first = Handler(firstRepository, firstUow, storage).HandleAsync(Command(firstFile), timeout.Token);
        await firstUow.SaveEntered.Task.WaitAsync(timeout.Token); // Parent locked, first CV not inserted yet.
        var second = Handler(secondRepository, secondUow, storage).HandleAsync(Command(secondFile), timeout.Token);
        await AssertWaitingThenReleaseAsync(database, secondContext, secondRepository, firstUow, first, second, timeout.Token);
        var results = await Task.WhenAll(first, second);
        Assert.True(results[0].Value!.IsCreated);
        Assert.False(results[1].Value!.IsCreated);
        Assert.Equal(results[0].Value!.Cv.Id, results[1].Value!.Cv.Id);
        await using var readContext = database.Context();
        var current = await readContext.JobSeekerCvs.AsNoTracking().SingleAsync(timeout.Token);
        Assert.Equal(storage.References[1], current.FileUrl);
        Assert.Equal(results[1].Value!.Cv.UploadedAtUtc, current.UploadedAtUtc);
        Assert.Equal(DateTimeKind.Utc, current.UploadedAtUtc.Kind);
        Assert.Empty(storage.Deleted);
    }

    [CvMySqlFact]
    public async Task ConcurrentFirstUploadsByDifferentOwners_ShouldAllSucceed()
    {
        string[] owners = ["new-1", "new-2", "new-3", "new-4"];
        await using var database = await TestDatabase.CreateAsync();
        await SeedCvAsync(database); // An existing index entry: every new owner falls into the gap before it.
        await database.AddOwnersAsync(owners);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var uploads = owners.Select(owner =>
        {
            var context = database.Context();
            return (Owner: owner, Context: context, Storage: new TestStorage(), File: File(),
                Uow: new TestUnitOfWork(new EfUnitOfWork(context)) { PauseSave = true });
        }).ToArray();
        try
        {
            var running = uploads.Select(upload => Record.ExceptionAsync(() =>
                Handler(new JobSeekerCvRepository(upload.Context), upload.Uow, upload.Storage, upload.Owner)
                    .HandleAsync(Command(upload.File), timeout.Token))).ToArray();
            // Every transaction has read "no CV yet" and still holds its locks before any INSERT runs.
            await Task.WhenAll(uploads.Select(upload => upload.Uow.SaveEntered.Task)).WaitAsync(timeout.Token);
            foreach (var upload in uploads) upload.Uow.ContinueSave.TrySetResult();
            var errors = await Task.WhenAll(running);

            Assert.All(errors, Assert.Null);
            await using var verification = database.Context();
            foreach (var upload in uploads)
            {
                var current = await verification.JobSeekerCvs.AsNoTracking().SingleAsync(cv => cv.JobSeekerId == upload.Owner, timeout.Token);
                Assert.Equal(Assert.Single(upload.Storage.References), current.FileUrl);
                Assert.Empty(upload.Storage.Deleted);
            }
        }
        finally
        {
            foreach (var upload in uploads) { upload.File.Dispose(); await upload.Context.DisposeAsync(); }
        }
    }

    [CvMySqlFact]
    public async Task DeadlockVictim_ShouldLeaveNoCvRowAndRemoveUploadedFile()
    {
        await using var database = await TestDatabase.CreateAsync();
        await database.AddOwnersAsync("new-1");
        await using var context = database.Context();
        var storage = new TestStorage();
        var uow = new TestUnitOfWork(new EfUnitOfWork(context)) { PauseSave = true };
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var file = File();
        var upload = Record.ExceptionAsync(() => Handler(new JobSeekerCvRepository(context), uow, storage, "new-1")
            .HandleAsync(Command(file), timeout.Token));
        await uow.SaveEntered.Task.WaitAsync(timeout.Token);

        // Force a genuine InnoDB deadlock: the rival blocks the CV insert, then waits for the owner row held by
        // the upload. Its extra writes make it the heavier transaction, so InnoDB rolls back the upload.
        await using var rival = database.Context();
        await using var rivalTransaction = await rival.Database.BeginTransactionAsync(timeout.Token);
        await rival.Database.ExecuteSqlRawAsync("""
            INSERT INTO jobseeker (id, location)
            WITH RECURSIVE n AS (SELECT 1 AS i UNION ALL SELECT i + 1 FROM n WHERE i < 50)
            SELECT CONCAT('rival-', i), ST_GeomFromText('POINT(10 10)',4326) FROM n
            """, timeout.Token);
        await rival.Database.ExecuteSqlRawAsync("SELECT id FROM jobseeker_cv WHERE jobseeker_id = 'new-1' FOR UPDATE", timeout.Token);
        var rivalWait = rival.Database.ExecuteSqlRawAsync("SELECT id FROM jobseeker WHERE id = 'new-1' FOR UPDATE", timeout.Token);
        await database.WaitForRowLockAsync(rival, timeout.Token);
        uow.ContinueSave.TrySetResult();

        var error = await upload;
        await rivalWait;
        await rivalTransaction.RollbackAsync(timeout.Token);
        // Either the provider's own error or the conflict (409) that the unit of work may translate it into.
        Assert.True(error is AppException conflict
            ? ReferenceEquals(conflict.ErrorCode, ErrorCode.ConcurrencyConflict)
            : error?.ToString().Contains("Deadlock found") == true, $"Expected a deadlock, got: {error}");
        Assert.Equal(1, uow.RollbackCalls);
        Assert.Equal(0, uow.CommitCalls);
        Assert.Equal(new[] { Assert.Single(storage.References) }, storage.Deleted);
        await using var verification = database.Context();
        Assert.False(await verification.JobSeekerCvs.AnyAsync(timeout.Token));
    }

    [CvMySqlFact]
    public async Task FailureAfterSqlSave_ShouldRollbackOldCvAndCompensateOnlyNewResource()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var seed = database.Context())
        {
            seed.JobSeekerCvs.Add(new JobSeekerCv { JobSeekerId = "owner", FileUrl = "old-resource", OriginalFileName = "old.pdf" });
            await seed.SaveChangesAsync();
        }
        await using var context = database.Context();
        var storage = new TestStorage();
        var uow = new TestUnitOfWork(new EfUnitOfWork(context)) { ThrowAfterSave = true };
        using var file = File();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Handler(new JobSeekerCvRepository(context), uow, storage).HandleAsync(Command(file)));
        await using var verification = database.Context();
        var current = await verification.JobSeekerCvs.AsNoTracking().SingleAsync();
        Assert.Equal("old-resource", current.FileUrl);
        Assert.Equal("old.pdf", current.OriginalFileName);
        Assert.Equal(new[] { Assert.Single(storage.References) }, storage.Deleted);
    }

    [Fact]
    public async Task Repository_ShouldRefuseMutationReadWithoutTransactionBeforeOpeningDatabase()
    {
        var options = new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=127.0.0.1;Database=unused;Uid=unused;Pwd=unused;", new MySqlServerVersion(new Version(8, 0, 21)),
                mysql => mysql.UseNetTopologySuite()).Options;
        await using var context = new CampusJobDbContext(options);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new JobSeekerCvRepository(context).GetForUpdateAsync("owner"));
    }

    [CvMySqlFact]
    public async Task DeleteAndCommit_ShouldRemoveRowFromDatabase()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var seed = database.Context())
        {
            seed.JobSeekerCvs.Add(new JobSeekerCv { JobSeekerId = "owner", FileUrl = "existing-file", OriginalFileName = "resume.pdf" });
            await seed.SaveChangesAsync();
        }
        await using var context = database.Context();
        var uow = new EfUnitOfWork(context);
        var handler = DeleteHandler(new JobSeekerCvRepository(context), uow);
        var result = await handler.HandleAsync(new DeleteCvCommand());
        Assert.True(result.IsSuccess);

        await using var verification = database.Context();
        var cv = await verification.JobSeekerCvs.AsNoTracking().FirstOrDefaultAsync(c => c.JobSeekerId == "owner");
        Assert.Null(cv);
    }

    [CvMySqlFact]
    public async Task DeleteFailureAfterSqlSave_ShouldRestoreOriginalCvAfterRollback()
    {
        await using var database = await TestDatabase.CreateAsync();
        var original = await SeedCvAsync(database);
        await using var context = database.Context();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var deleteWasFlushed = false;
        var uow = new TestUnitOfWork(new EfUnitOfWork(context))
        {
            ThrowAfterSave = true,
            AfterSave = async token =>
            {
                // Query the real table inside this transaction, not EF's tracked navigation.
                Assert.False(await context.JobSeekerCvs.AsNoTracking().AnyAsync(token));
                deleteWasFlushed = true;
            }
        };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DeleteHandler(new JobSeekerCvRepository(context), uow).HandleAsync(new DeleteCvCommand(), timeout.Token));

        Assert.Equal("Simulated failure after SQL flush, before commit.", error.Message);
        Assert.True(deleteWasFlushed);
        Assert.Equal(1, uow.RowsSaved);
        Assert.Equal(0, uow.CommitCalls);
        Assert.Equal(1, uow.RollbackCalls);
        Assert.Null(context.Database.CurrentTransaction);
        // A fresh context must see the committed original row, including all its metadata.
        await using var verification = database.Context();
        var restored = await verification.JobSeekerCvs.AsNoTracking().SingleAsync(timeout.Token);
        Assert.Equal(original.Id, restored.Id);
        Assert.Equal(original.JobSeekerId, restored.JobSeekerId);
        Assert.Equal(original.FileUrl, restored.FileUrl);
        Assert.Equal(original.OriginalFileName, restored.OriginalFileName);
        Assert.Equal(original.UploadedAtUtc, restored.UploadedAtUtc);
        Assert.True(await verification.JobSeekers.AnyAsync(profile => profile.Id == "owner", timeout.Token));
    }

    [CvMySqlFact]
    public async Task ConcurrentDeletes_ShouldSerializeAndRejectSecondWithCvNotFound()
    {
        await using var database = await TestDatabase.CreateAsync();
        await SeedCvAsync(database);
        await using var firstContext = database.Context();
        await using var secondContext = database.Context();
        var firstUow = new TestUnitOfWork(new EfUnitOfWork(firstContext)) { PauseSave = true };
        var secondUow = new TestUnitOfWork(new EfUnitOfWork(secondContext));
        var secondRepository = new SignallingRepository(new JobSeekerCvRepository(secondContext));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        var first = DeleteHandler(new JobSeekerCvRepository(firstContext), firstUow)
            .HandleAsync(new DeleteCvCommand(), timeout.Token);
        await firstUow.SaveEntered.Task.WaitAsync(timeout.Token);
        // Capture the expected business exception while still observing completion of both tasks.
        var second = Record.ExceptionAsync(() => DeleteHandler(secondRepository, secondUow)
            .HandleAsync(new DeleteCvCommand(), timeout.Token));
        await AssertWaitingThenReleaseAsync(database, secondContext, secondRepository, firstUow, first, second, timeout.Token);

        Assert.True((await first).IsSuccess);
        var error = Assert.IsType<AppException>(await second);
        Assert.Same(ErrorCode.CvNotFound, error.ErrorCode);
        Assert.Equal(ErrorType.NotFound, error.ErrorCode.Type); // HTTP middleware maps this to 404/2031.
        Assert.Equal(1, firstUow.CommitCalls);
        Assert.Equal(0, secondUow.CommitCalls);
        Assert.Equal(1, secondUow.RollbackCalls);
        Assert.Null(secondUow.RowsSaved);
        Assert.Null(secondRepository.LockedCvReference);
        await using var verification = database.Context();
        Assert.False(await verification.JobSeekerCvs.AnyAsync(timeout.Token));
        Assert.True(await verification.JobSeekers.AnyAsync(profile => profile.Id == "owner", timeout.Token));
    }

    [CvMySqlFact]
    public async Task DeleteBeforeUpload_ShouldSerializeAndLeaveOnlyNewCurrentCv()
    {
        await using var database = await TestDatabase.CreateAsync();
        var original = await SeedCvAsync(database);
        await using var deleteContext = database.Context();
        await using var uploadContext = database.Context();
        var deleteUow = new TestUnitOfWork(new EfUnitOfWork(deleteContext)) { PauseSave = true };
        var uploadUow = new TestUnitOfWork(new EfUnitOfWork(uploadContext));
        var uploadRepository = new SignallingRepository(new JobSeekerCvRepository(uploadContext));
        var storage = new TestStorage();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var file = File();

        var delete = DeleteHandler(new JobSeekerCvRepository(deleteContext), deleteUow)
            .HandleAsync(new DeleteCvCommand(), timeout.Token);
        await deleteUow.SaveEntered.Task.WaitAsync(timeout.Token);
        var upload = Handler(uploadRepository, uploadUow, storage).HandleAsync(Command(file), timeout.Token);
        await AssertWaitingThenReleaseAsync(database, uploadContext, uploadRepository, deleteUow, delete, upload, timeout.Token);

        Assert.True((await delete).IsSuccess);
        var uploaded = (await upload).Value!;
        Assert.True(uploaded.IsCreated);
        Assert.Null(uploadRepository.LockedCvReference); // Re-read after DELETE commit, not its earlier snapshot.
        Assert.Equal(1, deleteUow.CommitCalls);
        Assert.Equal(1, uploadUow.CommitCalls);
        await using var verification = database.Context();
        var current = await verification.JobSeekerCvs.AsNoTracking().SingleAsync(timeout.Token);
        Assert.NotEqual(original.Id, current.Id);
        Assert.Equal(uploaded.Cv.Id, current.Id);
        Assert.Equal(Assert.Single(storage.References), current.FileUrl);
        Assert.Equal("cv.pdf", current.OriginalFileName);
        Assert.Empty(storage.Deleted);
    }

    [CvMySqlFact]
    public async Task UploadBeforeDelete_ShouldSerializeAndDeleteTheNewCurrentCv()
    {
        await using var database = await TestDatabase.CreateAsync();
        var original = await SeedCvAsync(database);
        await using var uploadContext = database.Context();
        await using var deleteContext = database.Context();
        var uploadUow = new TestUnitOfWork(new EfUnitOfWork(uploadContext)) { PauseSave = true };
        var deleteUow = new TestUnitOfWork(new EfUnitOfWork(deleteContext));
        var deleteRepository = new SignallingRepository(new JobSeekerCvRepository(deleteContext));
        var storage = new TestStorage();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var file = File();

        var upload = Handler(new JobSeekerCvRepository(uploadContext), uploadUow, storage).HandleAsync(Command(file), timeout.Token);
        await uploadUow.SaveEntered.Task.WaitAsync(timeout.Token);
        var delete = DeleteHandler(deleteRepository, deleteUow).HandleAsync(new DeleteCvCommand(), timeout.Token);
        await AssertWaitingThenReleaseAsync(database, deleteContext, deleteRepository, uploadUow, upload, delete, timeout.Token);

        var uploaded = (await upload).Value!;
        Assert.False(uploaded.IsCreated);
        Assert.Equal(original.Id, uploaded.Cv.Id);
        Assert.True((await delete).IsSuccess);
        Assert.Equal(Assert.Single(storage.References), deleteRepository.LockedCvReference);
        Assert.Equal(1, uploadUow.CommitCalls);
        Assert.Equal(1, deleteUow.CommitCalls);
        await using var verification = database.Context();
        Assert.False(await verification.JobSeekerCvs.AnyAsync(timeout.Token));
        Assert.True(await verification.JobSeekers.AnyAsync(profile => profile.Id == "owner", timeout.Token));
        Assert.Empty(storage.Deleted); // Both old and new committed resources are retained for snapshots.
    }

    private static async Task<JobSeekerCv> SeedCvAsync(TestDatabase database)
    {
        await using var context = database.Context();
        var cv = new JobSeekerCv
        {
            JobSeekerId = "owner", FileUrl = "old-resource", OriginalFileName = "old.pdf",
            UploadedAtUtc = new DateTime(2026, 10, 24, 12, 0, 0, DateTimeKind.Utc)
        };
        context.JobSeekerCvs.Add(cv);
        await context.SaveChangesAsync();
        return cv;
    }

    private static async Task AssertWaitingThenReleaseAsync(TestDatabase database, CampusJobDbContext waitingContext,
        SignallingRepository waitingRepository, TestUnitOfWork leadingUow, Task leading, Task waiting, CancellationToken token)
    {
        try
        {
            await waitingRepository.LockEntered.Task.WaitAsync(token);
            // Observe a real InnoDB wait for these exact connections; a scheduling delay is not proof of serialization.
            await database.WaitForRowLockAsync(waitingContext, token);
            Assert.False(waiting.IsCompleted);
        }
        finally
        {
            leadingUow.ContinueSave.TrySetResult();
            await Task.WhenAll(leading, waiting).WaitAsync(token);
        }
    }

    private static MemoryStream File() => new(Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj\n<< /Type /Catalog >>\nendobj\n%%EOF\n"));
    private static UploadCvCommand Command(MemoryStream file) => new(file, "cv.pdf", "application/pdf", file.Length);
    private static UploadCvHandler Handler(IJobSeekerCvRepository repository, IUnitOfWork uow, IProtectedDocumentStorage storage, string ownerId = "owner") =>
        new(new User(ownerId), repository, storage, uow, new Clock(), new UploadCvValidator(), NullLogger<UploadCvHandler>.Instance);
    private static DeleteCvHandler DeleteHandler(IJobSeekerCvRepository repository, IUnitOfWork uow) =>
        new(new User(), repository, uow, NullLogger<DeleteCvHandler>.Instance);
    private sealed class User(string userId = "owner") : ICurrentUser
    {
        public string? UserId => userId;
        public bool IsAuthenticated => true;
        public string? Email => null;
        public string? Role => "JOBSEEKER";
    }
    private sealed class Clock : IClock { public DateTime UtcNow => DateTime.UtcNow; }
    private sealed class TestStorage : IProtectedDocumentStorage
    {
        public List<string> References { get; } = [];
        public List<string> Deleted { get; } = [];
        public Task<string> UploadPdfAsync(Stream content, string ownerId, CancellationToken cancellationToken = default)
        {
            var reference = "new-resource-" + Guid.NewGuid().ToString("N");
            References.Add(reference);
            return Task.FromResult(reference);
        }
        public Task DeleteUncommittedAsync(string resourceReference, string ownerId, CancellationToken cancellationToken = default)
        { Deleted.Add(resourceReference); return Task.CompletedTask; }
        public Task<ProtectedDocumentAccess> CreateReadAccessAsync(string resourceReference, string ownerId, bool download, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
    private sealed class SignallingRepository(IJobSeekerCvRepository inner) : IJobSeekerCvRepository
    {
        public TaskCompletionSource LockEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string? LockedCvReference { get; private set; }
        public Task<JobSeeker?> GetForReadAsync(string jobSeekerId, CancellationToken cancellationToken = default) => inner.GetForReadAsync(jobSeekerId, cancellationToken);
        public async Task<JobSeeker?> GetForUpdateAsync(string jobSeekerId, CancellationToken cancellationToken = default)
        {
            var pending = inner.GetForUpdateAsync(jobSeekerId, cancellationToken);
            LockEntered.TrySetResult();
            var profile = await pending;
            LockedCvReference = profile?.JobSeekerCv?.FileUrl;
            return profile;
        }
        public void Remove(JobSeekerCv cv) => inner.Remove(cv);
    }
    private sealed class TestUnitOfWork(IUnitOfWork inner) : IUnitOfWork
    {
        public bool PauseSave { get; init; }
        public bool ThrowAfterSave { get; init; }
        public Func<CancellationToken, Task>? AfterSave { get; init; }
        public int? RowsSaved { get; private set; }
        public int CommitCalls { get; private set; }
        public int RollbackCalls { get; private set; }
        public TaskCompletionSource SaveEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ContinueSave { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveEntered.TrySetResult();
            if (PauseSave) await ContinueSave.Task.WaitAsync(cancellationToken);
            var rows = await inner.SaveChangesAsync(cancellationToken);
            RowsSaved = rows;
            if (AfterSave is not null) await AfterSave(cancellationToken);
            if (ThrowAfterSave) throw new InvalidOperationException("Simulated failure after SQL flush, before commit.");
            return rows;
        }
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => inner.BeginTransactionAsync(cancellationToken);
        public Task BeginReadCommittedTransactionAsync(CancellationToken cancellationToken = default) => inner.BeginReadCommittedTransactionAsync(cancellationToken);
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        { CommitCalls++; return inner.CommitTransactionAsync(cancellationToken); }
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        { RollbackCalls++; return inner.RollbackTransactionAsync(cancellationToken); }
    }
    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly string _name = "campusjob_cv_test_" + Guid.NewGuid().ToString("N");
        private readonly MySqlConnectionStringBuilder _connection;
        private TestDatabase(string connectionString)
        {
            _connection = new(connectionString) { Database = string.Empty, Pooling = false };
        }
        public CampusJobDbContext Context()
        {
            var connection = new MySqlConnectionStringBuilder(_connection.ConnectionString) { Database = _name };
            return new(new DbContextOptionsBuilder<CampusJobDbContext>()
                .UseMySql(connection.ConnectionString, new MySqlServerVersion(new Version(8, 0, 21)), mysql => mysql.UseNetTopologySuite()).Options);
        }

        public async Task WaitForRowLockAsync(CampusJobDbContext waitingContext, CancellationToken token)
        {
            var connectionId = ((MySqlConnection)waitingContext.Database.GetDbConnection()).ServerThread;
            await using var observer = new MySqlConnection(_connection.ConnectionString);
            await observer.OpenAsync(token);
            // Opt-in concurrency tests require SELECT on these MySQL 8 Performance Schema tables.
            await using var command = new MySqlCommand("""
                SELECT COUNT(*)
                FROM performance_schema.data_lock_waits AS waits
                JOIN performance_schema.threads AS threads ON threads.THREAD_ID = waits.REQUESTING_THREAD_ID
                JOIN performance_schema.data_locks AS locks ON locks.ENGINE_LOCK_ID = waits.BLOCKING_ENGINE_LOCK_ID
                WHERE threads.PROCESSLIST_ID = @connectionId AND locks.OBJECT_SCHEMA = @database
                """, observer);
            command.Parameters.AddWithValue("@connectionId", connectionId);
            command.Parameters.AddWithValue("@database", _name);
            while (Convert.ToInt64(await command.ExecuteScalarAsync(token)) == 0)
                await Task.Delay(TimeSpan.FromMilliseconds(25), token);
        }
        public static async Task<TestDatabase> CreateAsync()
        {
            var database = new TestDatabase(Environment.GetEnvironmentVariable("CAMPUSJOB_CV_TEST_MYSQL")!);
            try
            {
                await database.ExecuteAsync($"CREATE DATABASE `{database._name}` CHARACTER SET utf8mb4");
                await database.ExecuteAsync($"""
                    CREATE TABLE `{database._name}`.jobseeker (
                        id varchar(50) PRIMARY KEY, address varchar(255) NULL, location POINT NOT NULL SRID 4326,
                        self_introduction TEXT NULL, profile_visibility enum('PUBLIC','HIDDEN') NOT NULL DEFAULT 'HIDDEN',
                        published_at DATETIME NULL
                    ) ENGINE=InnoDB;
                    CREATE TABLE `{database._name}`.jobseeker_cv (
                        id BIGINT AUTO_INCREMENT PRIMARY KEY, jobseeker_id varchar(50) NOT NULL UNIQUE,
                        file_url varchar(500) NOT NULL, original_file_name varchar(255) NULL,
                        uploaded_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                        FOREIGN KEY (jobseeker_id) REFERENCES jobseeker(id) ON DELETE CASCADE
                    ) ENGINE=InnoDB;
                    INSERT INTO `{database._name}`.jobseeker (id, location) VALUES ('owner', ST_GeomFromText('POINT(10 10)',4326));
                    """);
                return database;
            }
            catch { await database.DisposeAsync(); throw; }
        }
        public async Task AddOwnersAsync(params string[] ownerIds)
        {
            await using var connection = new MySqlConnection(_connection.ConnectionString);
            await connection.OpenAsync();
            foreach (var ownerId in ownerIds)
            {
                await using var command = new MySqlCommand(
                    $"INSERT INTO `{_name}`.jobseeker (id, location) VALUES (@id, ST_GeomFromText('POINT(10 10)',4326))", connection);
                command.Parameters.AddWithValue("@id", ownerId);
                await command.ExecuteNonQueryAsync();
            }
        }
        private async Task ExecuteAsync(string sql)
        {
            await using var connection = new MySqlConnection(_connection.ConnectionString);
            await connection.OpenAsync();
            await using var command = new MySqlCommand(sql, connection);
            await command.ExecuteNonQueryAsync();
        }
        public async ValueTask DisposeAsync()
        {
            if (!Regex.IsMatch(_name, "\\Acampusjob_cv_test_[a-f0-9]{32}\\z"))
                throw new InvalidOperationException("Refusing to remove an unexpected database.");
            await ExecuteAsync($"DROP DATABASE IF EXISTS `{_name}`");
        }
    }
}

public sealed class CvMySqlFactAttribute : FactAttribute
{
    public CvMySqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CAMPUSJOB_CV_TEST_MYSQL")))
            Skip = "Set CAMPUSJOB_CV_TEST_MYSQL to opt in to disposable MySQL database tests.";
    }
}
