using System.Text;
using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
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
        try
        {
            await secondRepository.LockEntered.Task.WaitAsync(timeout.Token);
            Assert.False(second.IsCompleted);
        }
        finally { firstUow.ContinueSave.TrySetResult(); }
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

    private static MemoryStream File() => new(Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj\n<< /Type /Catalog >>\nendobj\n%%EOF\n"));
    private static UploadCvCommand Command(MemoryStream file) => new(file, "cv.pdf", "application/pdf", file.Length);
    private static UploadCvHandler Handler(IJobSeekerCvRepository repository, IUnitOfWork uow, IProtectedDocumentStorage storage) =>
        new(new User(), repository, storage, uow, new Clock(), new UploadCvValidator(), NullLogger<UploadCvHandler>.Instance);
    private static DeleteCvHandler DeleteHandler(IJobSeekerCvRepository repository, IUnitOfWork uow) =>
        new(new User(), repository, uow, NullLogger<DeleteCvHandler>.Instance);
    private sealed class User : ICurrentUser
    {
        public string? UserId => "owner";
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
        public Task<JobSeeker?> GetForReadAsync(string jobSeekerId, CancellationToken cancellationToken = default) => inner.GetForReadAsync(jobSeekerId, cancellationToken);
        public Task<JobSeeker?> GetForUpdateAsync(string jobSeekerId, CancellationToken cancellationToken = default)
        {
            var pending = inner.GetForUpdateAsync(jobSeekerId, cancellationToken);
            LockEntered.TrySetResult();
            return pending;
        }
        public void Remove(JobSeekerCv cv) => inner.Remove(cv);
    }
    private sealed class TestUnitOfWork(IUnitOfWork inner) : IUnitOfWork
    {
        public bool PauseSave { get; init; }
        public bool ThrowAfterSave { get; init; }
        public TaskCompletionSource SaveEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ContinueSave { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveEntered.TrySetResult();
            if (PauseSave) await ContinueSave.Task.WaitAsync(cancellationToken);
            var rows = await inner.SaveChangesAsync(cancellationToken);
            if (ThrowAfterSave) throw new InvalidOperationException("Simulated failure after SQL flush, before commit.");
            return rows;
        }
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => inner.BeginTransactionAsync(cancellationToken);
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => inner.CommitTransactionAsync(cancellationToken);
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => inner.RollbackTransactionAsync(cancellationToken);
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
