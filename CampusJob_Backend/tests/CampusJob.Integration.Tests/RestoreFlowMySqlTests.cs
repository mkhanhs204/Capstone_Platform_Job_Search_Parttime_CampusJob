using System.Net;
using System.IO.Compression;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.API.Middleware;
using CampusJob.API.Services;
using CampusJob.Application;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.BackupAndRestore.Commands.CreateBackup;
using CampusJob.Application.Features.BackupAndRestore.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Backup;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Logging;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using CampusJob.Infrastructure.Restore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MySqlConnector;

namespace CampusJob.Integration.Tests;

public sealed class RestoreFlowMySqlTests
{
    // Explicit opt-in: all mutations are confined to disposable databases and one test account.
    [RestoreMySqlFact]
    public async Task IndependentRestore_AllowsSchemaWithoutEfHistory_ButRequiresApplicationTables()
    {
        await using var database = await DisposableDatabase.CreateAsync();
        var engine = new MySqlDatabaseRestoreEngine(Options.Create(new RestoreOption
        {
            Enabled = true, MySqlClientPath = ToolPath("mysql.exe"),
            CredentialsFile = database.RestoreCredentials,
            BackupDirectory = database.DirectoryPath, TimeoutMinutes = 1
        }), NullLogger<MySqlDatabaseRestoreEngine>.Instance);

        async Task<string> RestoreSqlAsync(string sql)
        {
            var target = $"campusjob_restore_{Guid.NewGuid():N}";
            database.TrackTarget(target);
            await database.GrantRestoreAsync(target);
            var key = $"backup-1-{Guid.NewGuid():N}.sql.gz";
            using var buffer = new MemoryStream();
            await using (var gzip = new GZipStream(buffer, CompressionLevel.Fastest, leaveOpen: true))
                await gzip.WriteAsync(Encoding.UTF8.GetBytes(sql));
            var bytes = buffer.ToArray();
            await File.WriteAllBytesAsync(Path.Combine(database.DirectoryPath, key), bytes);
            var artifact = new BackupArtifact(key, bytes.LongLength, Convert.ToHexString(SHA256.HashData(bytes)));
            await engine.RestoreAsync(artifact, target);
            return target;
        }

        const string schema = """
            CREATE TABLE roles(id INT);
            CREATE TABLE users(id INT);
            CREATE TABLE jobs(id INT);
            CREATE TABLE backup_records(id INT);
            CREATE TABLE restore_history(id INT);
            """;
        var restored = await RestoreSqlAsync(schema);
        Assert.True(await database.ExistsAsync(restored));
        await using (var primary = database.Context())
        {
            var blocked = await Assert.ThrowsAnyAsync<InvalidOperationException>(() =>
                DatabaseRestoreWorker.PromoteToPrimaryAsync(primary, restored, NullLogger.Instance, CancellationToken.None));
            Assert.Contains("__EFMigrationsHistory", blocked.Message);
            Assert.True(await primary.Users.AnyAsync(user => user.Id == "admin"));
        }

        var missing = await Assert.ThrowsAsync<MySqlRestoreException>(() =>
            RestoreSqlAsync(schema.Replace("CREATE TABLE jobs(id INT);", "")));
        Assert.Equal(RestoreStage.Verify, missing.Stage);
        Assert.Equal(1146, missing.Diagnostic.Number);
        Assert.Equal("jobs", missing.Table);
        Assert.Contains("bảng jobs", missing.Message);

        var invalid = await Assert.ThrowsAsync<MySqlRestoreException>(() =>
            RestoreSqlAsync("SELECT * FROM private_table;\n" + new string(' ', 1024 * 1024)));
        Assert.Equal(RestoreStage.Import, invalid.Stage);
        Assert.Equal(1146, invalid.Diagnostic.Number);
        Assert.Null(invalid.Table);
        Assert.DoesNotContain("private_table", invalid.Message);
    }

    [RestoreMySqlFact]
    public async Task HttpQueue_Workers_DumpAndRestore_WithFailureRecoveryAndConcurrentClaims()
    {
        await using var database = await DisposableDatabase.CreateAsync();
        var backupOptions = Options.Create(new BackupOption
        {
            Enabled = true, DatabaseName = database.SourceName,
            MySqlDumpPath = ToolPath("mysqldump.exe"),
            CredentialsFile = database.BackupCredentials,
            StorageDirectory = database.DirectoryPath, TimeoutMinutes = 1, LeaseMinutes = 6
        });
        var restoreOptions = Options.Create(new RestoreOption
        {
            Enabled = true, MySqlClientPath = ToolPath("mysql.exe"),
            CredentialsFile = database.RestoreCredentials,
            BackupDirectory = database.DirectoryPath, TimeoutMinutes = 1
        });
        var restoreEngine = new CountingEngine(new MySqlDatabaseRestoreEngine(restoreOptions,
            NullLogger<MySqlDatabaseRestoreEngine>.Instance));
        var backupEngine = new CountingBackupEngine(new MySqlDatabaseBackupEngine(backupOptions,
            NullLogger<MySqlDatabaseBackupEngine>.Instance));

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(x => x.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(RestoresController).Assembly);
        builder.Services.AddApplication();
        builder.Services.AddSingleton<ISystemAudit, SystemAudit>();
        builder.Services.AddScoped<CampusJobDbContext>(provider => database.Context(provider.GetRequiredService<ISystemAudit>()));
        builder.Services.AddScoped<IBackupRestoreHistoryRepository, BackupRestoreHistoryRepository>();
        builder.Services.AddScoped<IUserAccountRepository, UserAccountRepository>();
        builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        builder.Services.AddSingleton(backupOptions);
        builder.Services.AddSingleton<IDatabaseBackupEngine>(backupEngine);
        builder.Services.AddSingleton<IDatabaseRestoreEngine>(restoreEngine);
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        builder.Services.AddAuthentication("RestoreFlowTest")
            .AddScheme<AuthenticationSchemeOptions, AdminAuthentication>("RestoreFlowTest", _ => { });
        builder.Services.AddCustomAuthorization();
        await using var app = builder.Build();
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var token = timeout.Token;
        var scopes = app.Services.GetRequiredService<IServiceScopeFactory>();

        using var backupResponse = await client.PostAsJsonAsync("/api/admin/backups",
            new { BackupName = "Real flow test", Reason = "Disposable source database" }, token);
        Assert.Equal(HttpStatusCode.Accepted, backupResponse.StatusCode);
        var backup = (await backupResponse.Content.ReadFromJsonAsync<CreateBackupResponseDto>(token))!;
        using (var worker = new DatabaseBackupWorker(scopes, backupOptions,
                   NullLogger<DatabaseBackupWorker>.Instance, app.Services.GetRequiredService<ISystemAudit>()))
        using (var competingWorker = new DatabaseBackupWorker(scopes, backupOptions,
                   NullLogger<DatabaseBackupWorker>.Instance, app.Services.GetRequiredService<ISystemAudit>()))
        {
            await Task.WhenAll(worker.StartAsync(token), competingWorker.StartAsync(token));
            try
            {
                await WaitForAsync(async () =>
                {
                    var item = await client.GetFromJsonAsync<BackupHistoryDto>(
                        $"/api/admin/backups/{backup.BackupId}", token);
                    Assert.NotEqual("FAILED", item!.Status);
                    return item.Status == "COMPLETED";
                }, token);
            }
            finally { await Task.WhenAll(worker.StopAsync(CancellationToken.None), competingWorker.StopAsync(CancellationToken.None)); }
        }

        Assert.Equal(1, backupEngine.Calls);
        await using (var db = database.Context())
        {
            var completed = await db.BackupRecords.AsNoTracking().SingleAsync(row => row.Id == backup.BackupId, token);
            Assert.Equal(BackupRecordStatus.Completed, completed.Status);
            Assert.Equal("admin", completed.RequestedByUserId);
            Assert.Equal(1, completed.AttemptCount);
            Assert.NotNull(completed.StartedAtUtc);
            Assert.True(completed.CompletedAtUtc >= completed.StartedAtUtc);
            Assert.Null(completed.ErrorMessage);
            Assert.Null(completed.ExecutionToken);
            Assert.Null(completed.LeaseUntilUtc);
            Assert.Matches(@"\Abackup-[1-9][0-9]*-[a-f0-9]{32}\.sql\.gz\z", completed.StorageKey!);
            var file = Path.Combine(database.DirectoryPath, completed.StorageKey!);
            var bytes = await File.ReadAllBytesAsync(file, token);
            Assert.Equal(bytes.LongLength, completed.SizeBytes);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), completed.Sha256);
            await using var gzip = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress);
            using var reader = new StreamReader(gzip);
            Assert.Contains("restore-flow-admin", await reader.ReadToEndAsync(token));
            var events = await db.SystemLogs.Where(row => row.Source == nameof(DatabaseBackupWorker)).ToListAsync(token);
            Assert.Single(events, row => row.EventType == "BACKUP_STARTED" && row.ActorUserId == "admin");
            Assert.Single(events, row => row.EventType == "BACKUP_COMPLETED" && row.DurationMilliseconds >= 0);
        }

        // A real mysqldump failure must leave a terminal status, safe error and no partial file.
        backupOptions.Value.DatabaseName = "campusjob_missing_" + Guid.NewGuid().ToString("N");
        using (var failureResponse = await client.PostAsJsonAsync("/api/admin/backups",
                   new { BackupName = "Expected dump failure", Reason = "Missing disposable database" }, token))
        {
            Assert.Equal(HttpStatusCode.Accepted, failureResponse.StatusCode);
            var failure = (await failureResponse.Content.ReadFromJsonAsync<CreateBackupResponseDto>(token))!;
            using var worker = new DatabaseBackupWorker(scopes, backupOptions,
                NullLogger<DatabaseBackupWorker>.Instance, app.Services.GetRequiredService<ISystemAudit>());
            await worker.StartAsync(token);
            try
            {
                await WaitForAsync(async () =>
                {
                    var item = await client.GetFromJsonAsync<BackupHistoryDto>($"/api/admin/backups/{failure.BackupId}", token);
                    Assert.NotEqual("COMPLETED", item!.Status);
                    return item.Status == "FAILED";
                }, token);
            }
            finally { await worker.StopAsync(CancellationToken.None); }
            await using var db = database.Context();
            var failed = await db.BackupRecords.AsNoTracking().SingleAsync(row => row.Id == failure.BackupId, token);
            Assert.NotNull(failed.CompletedAtUtc);
            Assert.Null(failed.StorageKey);
            Assert.Null(failed.SizeBytes);
            Assert.Null(failed.Sha256);
            Assert.Equal("Backup creation failed. Check server logs.", failed.ErrorMessage);
            Assert.True(await db.SystemLogs.AnyAsync(row => row.EventType == "BACKUP_FAILED" && row.ActorUserId == "admin", token));
            Assert.Empty(Directory.GetFiles(database.DirectoryPath, "*.partial"));
            Assert.Single(Directory.GetFiles(database.DirectoryPath, "*.sql.gz"));
        }
        Assert.Equal(2, backupEngine.Calls);
        backupOptions.Value.DatabaseName = database.SourceName;

        var request = await QueueAsync(client, backup.BackupId, token);
        database.TrackTarget(request.TargetDatabase);
        await database.GrantRestoreAsync(request.TargetDatabase);
        await database.AssertSourceIsDeniedAsync();

        long abandonedId;
        await using (var db = database.Context())
        {
            var abandoned = new RestoreHistory
            {
                BackupId = backup.BackupId, Status = RestoreHistoryStatus.Running,
                RequestedAtUtc = DateTime.UtcNow.AddMinutes(-10),
                StartedAtUtc = DateTime.UtcNow.AddMinutes(-10),
                TargetDatabase = $"campusjob_restore_{Guid.NewGuid():N}"
            };
            db.RestoreHistories.Add(abandoned);
            await db.SaveChangesAsync(token);
            abandonedId = abandoned.Id;
        }

        using var first = new DatabaseRestoreWorker(scopes, restoreOptions,
            NullLogger<DatabaseRestoreWorker>.Instance);
        using var second = new DatabaseRestoreWorker(scopes, restoreOptions,
            NullLogger<DatabaseRestoreWorker>.Instance);
        await first.StartAsync(token);
        await second.StartAsync(token);
        try
        {
            var completed = await WaitForRestoreAsync(client, request.RestoreId, "COMPLETED", token);
            Assert.Equal(request.TargetDatabase, completed.TargetDatabase);
            Assert.Equal("admin", completed.RequestedByUserId);
            Assert.NotNull(completed.StartedAtUtc);
            Assert.NotNull(completed.CompletedAtUtc);
            Assert.Null(completed.ErrorMessage);
            Assert.Equal(1, restoreEngine.Calls);
            Assert.Equal(1L, await database.ScalarAsync<long>(
                $"SELECT COUNT(*) FROM `{request.TargetDatabase}`.`users` WHERE `id`='admin'"));
            var abandonedResult = await WaitForRestoreAsync(client, abandonedId, "FAILED", token);
            Assert.Contains("interrupted", abandonedResult.ErrorMessage);

            // A matching file size with the wrong checksum must fail before CREATE DATABASE.
            long corruptId;
            await using (var db = database.Context())
            {
                var original = await db.BackupRecords.AsNoTracking().SingleAsync(x => x.Id == backup.BackupId, token);
                var corrupt = new BackupRecord
                {
                    BackupName = "Corrupt checksum", Status = BackupRecordStatus.Completed,
                    StorageKey = original.StorageKey, SizeBytes = original.SizeBytes,
                    Sha256 = new string('0', 64)
                };
                db.BackupRecords.Add(corrupt);
                await db.SaveChangesAsync(token);
                corruptId = corrupt.Id;
            }
            var badRequest = await QueueAsync(client, corruptId, token);
            database.TrackTarget(badRequest.TargetDatabase);
            var failed = await WaitForRestoreAsync(client, badRequest.RestoreId, "FAILED", token);
            Assert.NotNull(failed.CompletedAtUtc);
            Assert.Contains("invalid", failed.ErrorMessage);
            Assert.False(await database.ExistsAsync(badRequest.TargetDatabase));

            // An existing destination must remain untouched, even when the request is replayed.
            await database.ExecuteAsync($"CREATE TABLE `{request.TargetDatabase}`.`restore_marker` (`id` int PRIMARY KEY)");
            await database.ExecuteAsync($"INSERT INTO `{request.TargetDatabase}`.`restore_marker` VALUES (1)");
            long replayId;
            await using (var db = database.Context())
            {
                var replay = new RestoreHistory
                {
                    BackupId = backup.BackupId, TargetDatabase = request.TargetDatabase,
                    Reason = "Existing target must fail"
                };
                db.RestoreHistories.Add(replay);
                await db.SaveChangesAsync(token);
                replayId = replay.Id;
            }
            var replayResult = await WaitForRestoreAsync(client, replayId, "FAILED", token);
            Assert.Contains("MySQL 1007", replayResult.ErrorMessage);
            Assert.Contains("tạo database", replayResult.ErrorMessage);
            Assert.Equal(1L, await database.ScalarAsync<long>(
                $"SELECT COUNT(*) FROM `{request.TargetDatabase}`.`restore_marker`"));
            Assert.Equal(3, restoreEngine.Calls);
            Assert.Equal(1L, await database.ScalarAsync<long>(
                $"SELECT COUNT(*) FROM `{database.SourceName}`.`users` WHERE `id`='admin'"));
        }
        finally
        {
            await Task.WhenAll(first.StopAsync(CancellationToken.None), second.StopAsync(CancellationToken.None));
            await app.StopAsync(CancellationToken.None);
        }
    }

    [RestoreMySqlFact]
    public async Task ApplyToPrimary_PreservesAllForeignKeys_AndHandlesSchemaDriftSafely()
    {
        await using var database = await DisposableDatabase.CreateAsync();
        var backupOptions = Options.Create(new BackupOption
        {
            Enabled = true, DatabaseName = database.SourceName,
            MySqlDumpPath = ToolPath("mysqldump.exe"),
            CredentialsFile = database.BackupCredentials,
            StorageDirectory = database.DirectoryPath, TimeoutMinutes = 1, LeaseMinutes = 6
        });
        var restoreOptions = Options.Create(new RestoreOption
        {
            Enabled = true, MySqlClientPath = ToolPath("mysql.exe"),
            CredentialsFile = database.RestoreCredentials,
            BackupDirectory = database.DirectoryPath, TimeoutMinutes = 1
        });
        var restoreEngine = new MySqlDatabaseRestoreEngine(restoreOptions, NullLogger<MySqlDatabaseRestoreEngine>.Instance);
        var backupEngine = new MySqlDatabaseBackupEngine(backupOptions, NullLogger<MySqlDatabaseBackupEngine>.Instance);

        var initialFkCount = await database.ScalarAsync<long>(
            $"SELECT COUNT(*) FROM information_schema.TABLE_CONSTRAINTS WHERE TABLE_SCHEMA = '{database.SourceName}' AND CONSTRAINT_TYPE = 'FOREIGN KEY'");
        Assert.True(initialFkCount >= 50, $"Expected migrated schema to have >= 50 FKs, found {initialFkCount}.");

        // Seed pre-backup data plus simulated legacy schema elements that will be dropped before restore.
        await database.ExecuteAsync(
            $"INSERT INTO `{database.SourceName}`.`categories` (`name`, `description`) VALUES ('Before Backup', 'Snapshot state');");
        await database.ExecuteAsync(
            $"CREATE TABLE `{database.SourceName}`.`legacy_dropped_table` (`id` INT PRIMARY KEY); " +
            $"INSERT INTO `{database.SourceName}`.`legacy_dropped_table` VALUES (1);");
        await database.ExecuteAsync(
            $"ALTER TABLE `{database.SourceName}`.`categories` ADD COLUMN `legacy_removed_col` VARCHAR(50) NULL DEFAULT 'old';");

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(x => x.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(RestoresController).Assembly);
        builder.Services.AddApplication();
        builder.Services.AddSingleton<ISystemAudit, SystemAudit>();
        builder.Services.AddScoped<CampusJobDbContext>(provider => database.Context(provider.GetRequiredService<ISystemAudit>()));
        builder.Services.AddScoped<IBackupRestoreHistoryRepository, BackupRestoreHistoryRepository>();
        builder.Services.AddScoped<IUserAccountRepository, UserAccountRepository>();
        builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        builder.Services.AddSingleton(backupOptions);
        builder.Services.AddSingleton<IDatabaseBackupEngine>(backupEngine);
        builder.Services.AddSingleton<IDatabaseRestoreEngine>(restoreEngine);
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        builder.Services.AddAuthentication("RestoreFlowTest")
            .AddScheme<AuthenticationSchemeOptions, AdminAuthentication>("RestoreFlowTest", _ => { });
        builder.Services.AddCustomAuthorization();
        await using var app = builder.Build();
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var token = timeout.Token;
        var scopes = app.Services.GetRequiredService<IServiceScopeFactory>();

        // 1. Create backup containing the pre-backup row + legacy table/column.
        using var backupResponse = await client.PostAsJsonAsync("/api/admin/backups",
            new { BackupName = "Primary promote FK test", Reason = "Verify FK preservation" }, token);
        Assert.Equal(HttpStatusCode.Accepted, backupResponse.StatusCode);
        var backup = (await backupResponse.Content.ReadFromJsonAsync<CreateBackupResponseDto>(token))!;
        using (var backupWorker = new DatabaseBackupWorker(scopes, backupOptions,
                   NullLogger<DatabaseBackupWorker>.Instance, app.Services.GetRequiredService<ISystemAudit>()))
        {
            await backupWorker.StartAsync(token);
            try
            {
                await WaitForAsync(async () =>
                {
                    var item = await client.GetFromJsonAsync<BackupHistoryDto>($"/api/admin/backups/{backup.BackupId}", token);
                    Assert.NotEqual("FAILED", item!.Status);
                    return item.Status == "COMPLETED";
                }, token);
            }
            finally { await backupWorker.StopAsync(CancellationToken.None); }
        }

        // 2. Simulate newer migrations + post-backup mutations in primary DB.
        await database.ExecuteAsync($"DROP TABLE `{database.SourceName}`.`legacy_dropped_table`;");
        await database.ExecuteAsync($"ALTER TABLE `{database.SourceName}`.`categories` DROP COLUMN `legacy_removed_col`;");
        await database.ExecuteAsync(
            $"INSERT INTO `{database.SourceName}`.`categories` (`name`, `description`) VALUES ('After Backup', 'Should be reverted');");
        await using (var db = database.Context())
        {
            var adminRoleId = await db.Roles.Where(role => role.Name == "ADMIN").Select(role => role.Id).SingleAsync(token);
            db.Users.Add(new User
            {
                Id = "admin-2", Username = "restore-flow-admin-2", Email = "restore-flow-2@test.local",
                RoleId = adminRoleId, AccountStatus = AccountStatus.Active, PasswordHash = "test-only"
            });
            await db.SaveChangesAsync(token);
        }

        // 3. Queue restore with ApplyToPrimary = true.
        using var restoreResponse = await client.PostAsJsonAsync("/api/admin/restores",
            new { BackupId = backup.BackupId, Reason = "Promote to primary", ApplyToPrimary = true }, token);
        Assert.Equal(HttpStatusCode.Accepted, restoreResponse.StatusCode);
        var restoreRequest = (await restoreResponse.Content.ReadFromJsonAsync<CreateRestoreResponse>(token))!;
        database.TrackTarget(restoreRequest.TargetDatabase);
        await database.GrantRestoreAsync(restoreRequest.TargetDatabase);

        using var restoreWorker = new DatabaseRestoreWorker(scopes, restoreOptions,
            NullLogger<DatabaseRestoreWorker>.Instance);
        await restoreWorker.StartAsync(token);
        try
        {
            var completed = await WaitForRestoreAsync(client, restoreRequest.RestoreId, "COMPLETED", token);
            Assert.Null(completed.ErrorMessage);

            // 4. Verify ALL FKs are preserved, legacy table was not resurrected, data reverted, and ADMIN preserved.
            var afterFkCount = await database.ScalarAsync<long>(
                $"SELECT COUNT(*) FROM information_schema.TABLE_CONSTRAINTS WHERE TABLE_SCHEMA = '{database.SourceName}' AND CONSTRAINT_TYPE = 'FOREIGN KEY'");
            Assert.Equal(initialFkCount, afterFkCount);

            var legacyTableExists = await database.ScalarAsync<long>(
                $"SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = '{database.SourceName}' AND TABLE_NAME = 'legacy_dropped_table'");
            Assert.Equal(0L, legacyTableExists);

            Assert.Equal(1L, await database.ScalarAsync<long>(
                $"SELECT COUNT(*) FROM `{database.SourceName}`.`categories` WHERE `name` = 'Before Backup'"));
            Assert.Equal(0L, await database.ScalarAsync<long>(
                $"SELECT COUNT(*) FROM `{database.SourceName}`.`categories` WHERE `name` = 'After Backup'"));
            Assert.Equal(1L, await database.ScalarAsync<long>(
                $"SELECT COUNT(*) FROM `{database.SourceName}`.`users` WHERE `id` = 'admin-2'"));
        }
        finally
        {
            await restoreWorker.StopAsync(CancellationToken.None);
            await app.StopAsync(CancellationToken.None);
        }
    }

    private static string ToolPath(string filename) => Path.Combine(
        Environment.GetEnvironmentVariable("CAMPUSJOB_RESTORE_TEST_MYSQL_BIN") ??
        @"C:\Program Files\MySQL\MySQL Server 8.0\bin", filename);

    private static async Task<CreateRestoreResponse> QueueAsync(HttpClient client, long backupId, CancellationToken token)
    {
        using var response = await client.PostAsJsonAsync("/api/admin/restores",
            new { BackupId = backupId, Reason = "Verify isolated restore" }, token);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var request = (await response.Content.ReadFromJsonAsync<CreateRestoreResponse>(token))!;
        Assert.Equal("QUEUED", request.Status);
        return request;
    }

    private static async Task<RestoreHistoryDto> WaitForRestoreAsync(HttpClient client, long id,
        string status, CancellationToken token)
    {
        RestoreHistoryDto? result = null;
        await WaitForAsync(async () =>
        {
            result = await client.GetFromJsonAsync<RestoreHistoryDto>($"/api/admin/restores/{id}", token);
            if (status == "COMPLETED") Assert.True(result!.Status != "FAILED", result.ErrorMessage);
            return result!.Status == status;
        }, token);
        return result!;
    }

    private static async Task WaitForAsync(Func<Task<bool>> predicate, CancellationToken token)
    {
        while (!await predicate()) await Task.Delay(100, token);
    }

    private sealed class CountingEngine(IDatabaseRestoreEngine inner) : IDatabaseRestoreEngine
    {
        private int calls;
        public int Calls => Volatile.Read(ref calls);
        public bool IsEnabled => inner.IsEnabled;
        public Task RestoreAsync(BackupArtifact artifact, string targetDatabase, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref calls);
            return inner.RestoreAsync(artifact, targetDatabase, cancellationToken);
        }
    }

    private sealed class CountingBackupEngine(IDatabaseBackupEngine inner) : IDatabaseBackupEngine
    {
        private int calls;
        public int Calls => Volatile.Read(ref calls);
        public bool IsEnabled => inner.IsEnabled;
        public Task<BackupArtifact> CreateAsync(long backupId, string executionToken, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref calls);
            return inner.CreateAsync(backupId, executionToken, cancellationToken);
        }
    }

    private sealed class AdminAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var identity = new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, "admin"), new Claim(ClaimTypes.Role, "ADMIN")], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private sealed class DisposableDatabase : IAsyncDisposable
    {
        private readonly MySqlConnectionStringBuilder root;
        private readonly HashSet<string> targets = [];
        private readonly string user = "cj_restore_" + Guid.NewGuid().ToString("N")[..16];
        private readonly string password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        private bool userCreated;
        private bool sourceCreated;
        public string SourceName { get; } = "campusjob_restore_test_" + Guid.NewGuid().ToString("N");
        public string DirectoryPath { get; } = Path.Combine(Path.GetTempPath(), "campusjob-restore-flow-" + Guid.NewGuid().ToString("N"));
        public string BackupCredentials => Path.Combine(DirectoryPath, "backup.cnf");
        public string RestoreCredentials => Path.Combine(DirectoryPath, "restore.cnf");

        private DisposableDatabase(string connectionString)
        {
            root = new MySqlConnectionStringBuilder(connectionString) { Database = "", Pooling = false };
            if (root.Server is not ("127.0.0.1" or "localhost"))
                throw new InvalidOperationException("Restore flow tests require an explicit local MySQL connection.");
            root.Server = "127.0.0.1";
        }

        public CampusJobDbContext Context(ISystemAudit? audit = null)
        {
            var connection = new MySqlConnectionStringBuilder(root.ConnectionString) { Database = SourceName };
            return new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
                .UseMySql(connection.ConnectionString, new MySqlServerVersion(new Version(8, 0, 21)),
                    x => x.UseNetTopologySuite()).AddInterceptors(new AuditTransactionInterceptor()).Options, audit);
        }

        public static async Task<DisposableDatabase> CreateAsync()
        {
            var database = new DisposableDatabase(Environment.GetEnvironmentVariable("CAMPUSJOB_RESTORE_TEST_MYSQL")!);
            try
            {
                Directory.CreateDirectory(database.DirectoryPath);
                await database.ExecuteAsync($"CREATE DATABASE `{database.SourceName}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");
                database.sourceCreated = true;
                await using (var db = database.Context())
                {
                    await db.Database.MigrateAsync();
                    // The baseline migration already seeds roles; use its actual ADMIN ID.
                    var adminRoleId = await db.Roles.Where(role => role.Name == "ADMIN").Select(role => role.Id).SingleAsync();
                    db.Users.Add(new User
                    {
                        Id = "admin", Username = "restore-flow-admin", Email = "restore-flow@test.local",
                        RoleId = adminRoleId, AccountStatus = AccountStatus.Active, PasswordHash = "test-only"
                    });
                    await db.SaveChangesAsync();
                }
                await database.ExecuteAsync($"CREATE USER '{database.user}'@'127.0.0.1' IDENTIFIED BY '{database.password}'");
                database.userCreated = true;
                await database.WriteCredentialsAsync(database.BackupCredentials, database.root.UserID, database.root.Password);
                await database.WriteCredentialsAsync(database.RestoreCredentials, database.user, database.password);
                return database;
            }
            catch
            {
                await database.DisposeAsync();
                throw;
            }
        }

        public void TrackTarget(string target)
        {
            if (!Regex.IsMatch(target, @"\Acampusjob_restore_[a-f0-9]{32}\z"))
                throw new InvalidOperationException("Refusing a non-test restore target.");
            targets.Add(target);
        }

        public Task GrantRestoreAsync(string target)
        {
            if (!targets.Contains(target)) throw new InvalidOperationException("Target is not owned by this test.");
            // Escape underscores: GRANT database names otherwise interpret them as wildcards.
            var grantTarget = target.Replace("_", @"\_");
            return ExecuteAsync($"GRANT ALL PRIVILEGES ON `{grantTarget}`.* TO '{user}'@'127.0.0.1'");
        }

        public async Task AssertSourceIsDeniedAsync()
        {
            var connection = new MySqlConnectionStringBuilder(root.ConnectionString)
            {
                UserID = user, Password = password, Database = SourceName
            };
            await using var client = new MySqlConnection(connection.ConnectionString);
            var error = await Assert.ThrowsAsync<MySqlException>(() => client.OpenAsync());
            Assert.Equal(1044, error.Number);
        }

        private async Task WriteCredentialsAsync(string path, string username, string secret)
        {
            static string Quote(string value) => "\"" + value.Replace("\\", "\\\\")
                .Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";
            var sslMode = root.SslMode == MySqlSslMode.Disabled ? "DISABLED" : "REQUIRED";
            await File.WriteAllTextAsync(path,
                $"[client]\nhost=127.0.0.1\nport={root.Port}\nprotocol=TCP\n" +
                $"user={Quote(username)}\npassword={Quote(secret)}\nssl-mode={sslMode}\n", new UTF8Encoding(false));
        }

        public async Task ExecuteAsync(string sql)
        {
            await using var connection = new MySqlConnection(root.ConnectionString);
            await connection.OpenAsync();
            await using var command = new MySqlCommand(sql, connection) { CommandTimeout = 30 };
            await command.ExecuteNonQueryAsync();
        }

        public async Task<T> ScalarAsync<T>(string sql)
        {
            await using var connection = new MySqlConnection(root.ConnectionString);
            await connection.OpenAsync();
            await using var command = new MySqlCommand(sql, connection);
            return (T)Convert.ChangeType((await command.ExecuteScalarAsync())!, typeof(T));
        }

        public async Task<bool> ExistsAsync(string name)
        {
            await using var connection = new MySqlConnection(root.ConnectionString);
            await connection.OpenAsync();
            await using var command = new MySqlCommand(
                "SELECT COUNT(*) FROM information_schema.SCHEMATA WHERE SCHEMA_NAME=@name", connection);
            command.Parameters.AddWithValue("name", name);
            return Convert.ToInt64(await command.ExecuteScalarAsync()) != 0;
        }

        public async ValueTask DisposeAsync()
        {
            foreach (var target in targets)
            {
                if (!Regex.IsMatch(target, @"\Acampusjob_restore_[a-f0-9]{32}\z"))
                    throw new InvalidOperationException("Refusing unsafe database cleanup.");
                await ExecuteAsync($"DROP DATABASE IF EXISTS `{target}`");
            }
            if (userCreated) await ExecuteAsync($"DROP USER '{user}'@'127.0.0.1'");
            if (sourceCreated && Regex.IsMatch(SourceName, @"\Acampusjob_restore_test_[a-f0-9]{32}\z"))
                await ExecuteAsync($"DROP DATABASE `{SourceName}`");
            var resolved = Path.GetFullPath(DirectoryPath);
            var parent = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);
            if (Path.GetDirectoryName(resolved) != parent ||
                !Regex.IsMatch(Path.GetFileName(resolved), @"\Acampusjob-restore-flow-[a-f0-9]{32}\z"))
                throw new InvalidOperationException("Refusing unsafe file cleanup.");
            if (Directory.Exists(resolved)) Directory.Delete(resolved, recursive: true);
        }
    }
}

public sealed class RestoreMySqlFactAttribute : FactAttribute
{
    public RestoreMySqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CAMPUSJOB_RESTORE_TEST_MYSQL")))
            Skip = "Set CAMPUSJOB_RESTORE_TEST_MYSQL to run the isolated MySQL backup/restore flow.";
    }
}
