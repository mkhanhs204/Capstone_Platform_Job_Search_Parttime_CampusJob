using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Infrastructure;
using CampusJob.Infrastructure.Backup;
using CampusJob.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CampusJob.Integration.Tests;

public sealed class BackupInfrastructureTests
{
    [Fact]
    public void MissingConfiguration_ResolvesDisabledEngineAndRegistersOneWorker()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(new ConfigurationBuilder().Build());
        Assert.Single(services, x => x.ServiceType == typeof(IHostedService) &&
            x.ImplementationType == typeof(DatabaseBackupWorker));
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        Assert.False(scope.ServiceProvider.GetRequiredService<IDatabaseBackupEngine>().IsEnabled);
    }

    [Fact]
    public void EnabledBackup_RejectsMissingFilesAndInvalidExecutionSettings()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Backup:Enabled"] = "true",
            ["Backup:DatabaseName"] = "--invalid-database",
            ["Backup:TimeoutMinutes"] = "20",
            ["Backup:LeaseMinutes"] = "10",
            ["Backup:DailyHourVietnam"] = "24"
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration);
        using var provider = services.BuildServiceProvider();
        var exception = Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<IOptions<BackupOption>>().Value);
        Assert.Contains(exception.Failures, x => x.Contains("MySqlDumpPath"));
        Assert.Contains(exception.Failures, x => x.Contains("CredentialsFile"));
        Assert.Contains(exception.Failures, x => x.Contains("DatabaseName"));
        Assert.Contains(exception.Failures, x => x.Contains("lease"));
        Assert.Contains(exception.Failures, x => x.Contains("DailyHourVietnam"));
    }

    [Fact]
    public async Task DisabledWorker_DoesNotOpenDatabaseScopes()
    {
        using var worker = new DatabaseBackupWorker(new RejectScopeFactory(),
            Options.Create(new BackupOption()), NullLogger<DatabaseBackupWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);
        await worker.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(2));
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task DisabledEngine_RejectsExecutionBeforeCreatingFiles()
    {
        var engine = Engine(new BackupOption());
        var exception = await Assert.ThrowsAsync<AppException>(() =>
            engine.CreateAsync(1, Guid.NewGuid().ToString("N")));
        Assert.Same(ErrorCode.BackupUnavailable, exception.ErrorCode);
    }

    [Fact]
    public async Task InvalidExecutionToken_IsRejectedBeforeUsingItAsAFileName()
    {
        var engine = Engine(new BackupOption { Enabled = true });
        await Assert.ThrowsAsync<ArgumentException>(() => engine.CreateAsync(1, "../outside"));
    }

    [Fact]
    public async Task CancelledRequest_DoesNotCreateDirectoryOrStartDumpProcess()
    {
        var directory = Path.Combine(Path.GetTempPath(), "campusjob-cancelled-backup-" + Guid.NewGuid().ToString("N"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var engine = Engine(new BackupOption
        {
            Enabled = true, StorageDirectory = directory, MySqlDumpPath = "must-not-be-started"
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            engine.CreateAsync(1, Guid.NewGuid().ToString("N"), cancellation.Token));
        Assert.False(Directory.Exists(directory));
    }

    [Fact]
    public async Task FailedChildProcess_UsesRedirectedStreamsAndCleansPartialFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), "campusjob-engine-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            // dotnet rejects the mysqldump arguments without accessing any database.
            var engine = Engine(new BackupOption
            {
                Enabled = true,
                MySqlDumpPath = "dotnet",
                CredentialsFile = Path.Combine(directory, "unused.cnf"),
                StorageDirectory = directory,
                DatabaseName = "unused"
            });
            using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                engine.CreateAsync(1, Guid.NewGuid().ToString("N"), cancellation.Token));
            Assert.StartsWith("mysqldump failed with exit code", exception.Message);
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory);
        }
    }

    private static MySqlDatabaseBackupEngine Engine(BackupOption options) =>
        new(Options.Create(options), NullLogger<MySqlDatabaseBackupEngine>.Instance);

    private sealed class RejectScopeFactory : IServiceScopeFactory
    {
        public IServiceScope CreateScope() => throw new InvalidOperationException("Disabled worker must not access a database.");
    }
}
