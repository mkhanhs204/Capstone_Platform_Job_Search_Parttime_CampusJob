using System.Security.Cryptography;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.BackupAndRestore.Commands.CreateBackup;
using CampusJob.Infrastructure;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Restore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CampusJob.Integration.Tests;

public sealed class RestoreInfrastructureTests
{
    [Fact]
    public void MissingConfiguration_ResolvesDisabledEngineAndOneRestoreWorker()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(new ConfigurationBuilder().Build());
        Assert.Single(services, x => x.ServiceType == typeof(IHostedService) &&
            x.ImplementationType == typeof(DatabaseRestoreWorker));
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        Assert.False(scope.ServiceProvider.GetRequiredService<IDatabaseRestoreEngine>().IsEnabled);
    }

    [Fact]
    public void EnabledRestore_RejectsIncompleteConfiguration()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Restore:Enabled"] = "true",
                ["Restore:TimeoutMinutes"] = "0"
            }).Build());
        using var provider = services.BuildServiceProvider();
        var error = Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<IOptions<RestoreOption>>().Value);
        Assert.Contains(error.Failures, x => x.Contains("MySqlClientPath"));
        Assert.Contains(error.Failures, x => x.Contains("CredentialsFile"));
        Assert.Contains(error.Failures, x => x.Contains("BackupDirectory"));
        Assert.Contains(error.Failures, x => x.Contains("TimeoutMinutes"));
    }

    [Fact]
    public async Task DisabledWorker_DoesNotOpenDatabaseScopes()
    {
        using var worker = new DatabaseRestoreWorker(new RejectScopes(),
            Options.Create(new RestoreOption()), NullLogger<DatabaseRestoreWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);
        await worker.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(2));
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task DisabledEngine_RejectsExecutionBeforeOpeningFiles()
    {
        var error = await Assert.ThrowsAsync<AppException>(() => Engine(new RestoreOption())
            .RestoreAsync(new BackupArtifact("", 0, ""), "campusjob"));
        Assert.Equal(ErrorCode.RestoreUnavailable, error.ErrorCode);
    }

    [Theory]
    [InlineData("campusjob")]
    [InlineData("mysql")]
    [InlineData("campusjob_restore_unsafe`; DROP DATABASE campusjob;")]
    public async Task Engine_RejectsNonGeneratedDatabaseNames(string target)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Engine(new RestoreOption { Enabled = true })
            .RestoreAsync(new BackupArtifact("", 0, ""), target));
    }

    [Theory]
    [InlineData("size")]
    [InlineData("hash")]
    [InlineData("gzip")]
    [InlineData("path")]
    public async Task InvalidArtifact_IsRejectedBeforeStartingMysql(string failure)
    {
        var key = $"backup-1-{Guid.NewGuid():N}.sql.gz";
        var path = Path.Combine(Path.GetTempPath(), key);
        try
        {
            byte[] data = [1, 2, 3, 4];
            await File.WriteAllBytesAsync(path, data);
            var artifact = new BackupArtifact(key, data.Length,
                Convert.ToHexString(SHA256.HashData(data)));
            artifact = failure switch
            {
                "size" => artifact with { SizeBytes = 100 },
                "hash" => artifact with { Sha256 = new string('0', 64) },
                "path" => artifact with { StorageKey = "../outside.sql.gz" },
                _ => artifact
            };
            await Assert.ThrowsAsync<InvalidDataException>(() => Engine(new RestoreOption
            {
                Enabled = true, BackupDirectory = Path.GetTempPath(),
                MySqlClientPath = "must-not-be-started"
            }).RestoreAsync(artifact, $"campusjob_restore_{Guid.NewGuid():N}"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static MySqlDatabaseRestoreEngine Engine(RestoreOption options) =>
        new(Options.Create(options), NullLogger<MySqlDatabaseRestoreEngine>.Instance);

    private sealed class RejectScopes : IServiceScopeFactory
    {
        public IServiceScope CreateScope() =>
            throw new InvalidOperationException("Disabled workers must not access the database.");
    }
}
