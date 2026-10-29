using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.BackupAndRestore.Commands.CreateBackup;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.Restore;

public sealed class MySqlDatabaseRestoreEngine(
    IOptions<RestoreOption> options,
    ILogger<MySqlDatabaseRestoreEngine> logger)
    : IDatabaseRestoreEngine
{
    public bool IsEnabled => options.Value.Enabled;

    public async Task RestoreAsync(
        BackupArtifact artifact,
        string targetDatabase,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!IsEnabled)
            throw new AppException(ErrorCode.RestoreUnavailable);

        ArgumentNullException.ThrowIfNull(artifact);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetDatabase);

        if (!Regex.IsMatch(
                targetDatabase,
                @"\Acampusjob_restore_[0-9a-f]{32}\z"))
        {
            throw new ArgumentException(
                "Invalid target database name.");
        }

        if (artifact.SizeBytes <= 0 ||
            !Regex.IsMatch(
                artifact.StorageKey ?? string.Empty,
                @"\Abackup-[1-9][0-9]*-[0-9a-f]{32}\.sql\.gz\z") ||
            !Regex.IsMatch(
                artifact.Sha256 ?? string.Empty,
                @"\A[0-9a-fA-F]{64}\z"))
        {
            throw new InvalidDataException(
                "Invalid backup metadata.");
        }

        var settings = options.Value;

        var path = Path.Combine(
            Path.GetFullPath(settings.BackupDirectory),
            artifact.StorageKey!);

        using var timeout =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken);

        timeout.CancelAfter(
            TimeSpan.FromMinutes(settings.TimeoutMinutes));

        var token = timeout.Token;

        try
        {
            await using var file = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                65536,
                useAsync: true);

            if (file.Length != artifact.SizeBytes)
            {
                throw new InvalidDataException(
                    "Backup size does not match.");
            }

            var actualHash =
                await SHA256.HashDataAsync(file, token);

            var expectedHash =
                Convert.FromHexString(artifact.Sha256!);

            if (!CryptographicOperations.FixedTimeEquals(
                    actualHash,
                    expectedHash))
            {
                throw new InvalidDataException(
                    "Backup checksum does not match.");
            }

            file.Position = 0;

            await using (var gzip = new GZipStream(
                file,
                CompressionMode.Decompress,
                leaveOpen: true))
            {
                var firstByte = new byte[1];

                if (await gzip.ReadAsync(
                        firstByte.AsMemory(),
                        token) == 0)
                {
                    throw new InvalidDataException(
                        "Backup contains no SQL.");
                }

                await gzip.CopyToAsync(Stream.Null, token);
            }

            file.Position = 0;

            await ExecuteSqlAsync(
                null,
                $"CREATE DATABASE `{targetDatabase}` " +
                "CHARACTER SET utf8mb4 " +
                "COLLATE utf8mb4_unicode_ci;",
                token);

            await using (var gzip = new GZipStream(
                file,
                CompressionMode.Decompress,
                leaveOpen: true))
            {
                await RunMysqlAsync(
                    targetDatabase,
                    gzip,
                    token);
            }
            await ExecuteSqlAsync(
                targetDatabase,
                "SELECT 1 FROM `roles` LIMIT 0;" +
                "SELECT 1 FROM `users` LIMIT 0;" +
                "SELECT 1 FROM `jobs` LIMIT 0;" +
                "SELECT 1 FROM `backup_records` LIMIT 0;" +
                "SELECT 1 FROM `restore_history` LIMIT 0;" +
                "SELECT 1 FROM `__EFMigrationsHistory` LIMIT 0;",
                token);
        }
        catch (Exception ex)
            when (timeout.IsCancellationRequested)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(
                    "Restore was canceled.",
                    ex,
                    cancellationToken);
            }

            throw new TimeoutException(
                "Restore exceeded its configured timeout.",
                ex);
        }
    }

    private async Task ExecuteSqlAsync(
        string? database,
        string sql,
        CancellationToken token)
    {
        await using var input = new MemoryStream(
            Encoding.UTF8.GetBytes(sql));

        await RunMysqlAsync(database, input, token);
    }

    private async Task RunMysqlAsync(
        string? database,
        Stream input,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        var settings = options.Value;

        var start = new ProcessStartInfo(
            settings.MySqlClientPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        start.Environment["MYSQL_TEST_LOGIN_FILE"] =
            Path.Combine(
                Path.GetTempPath(),
                $"campusjob-no-login-{Guid.NewGuid():N}.cnf");

        start.Environment.Remove("MYSQL_PWD");

        start.ArgumentList.Add(
            $"--defaults-file={settings.CredentialsFile}");

        foreach (var argument in new[]
        {
            "--default-character-set=utf8mb4",
            "--binary-mode",
            "--batch",
            "--skip-force",
            "--skip-reconnect",
            "--local-infile=0"
        })
        {
            start.ArgumentList.Add(argument);
        }

        if (database is not null)
        {
            start.ArgumentList.Add(
                $"--database={database}");
        }

        using var process = new Process
        {
            StartInfo = start
        };

        var started = false;
        Task stdout = Task.CompletedTask;
        Task stderr = Task.CompletedTask;

        try
        {
            started = process.Start();

            if (!started)
            {
                throw new InvalidOperationException(
                    "Could not start mysql.");
            }

            using var killOnCancel =
                token.Register(() => TryKill(process));

            stdout = process.StandardOutput.BaseStream
                .CopyToAsync(Stream.Null);

            stderr = process.StandardError.BaseStream
                .CopyToAsync(Stream.Null);

            await input.CopyToAsync(
                process.StandardInput.BaseStream,
                token);

            process.StandardInput.Close();

            await process.WaitForExitAsync(token);

            await Task.WhenAll(stdout, stderr)
                .WaitAsync(token);

            token.ThrowIfCancellationRequested();

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"mysql failed with exit code {process.ExitCode}.");
            }
        }
        finally
        {
            if (started)
            {
                TryKill(process);

                try
                {
                    await Task.WhenAll(
                            process.WaitForExitAsync(),
                            stdout,
                            stderr)
                        .WaitAsync(TimeSpan.FromSeconds(5));
                }
                catch (Exception ex)
                {
                    logger.LogWarning(
                        ex,
                        "Could not finish mysql process cleanup.");
                }
            }
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(
                    entireProcessTree: true);
            }
        }
        catch (Exception ex)
            when (ex is InvalidOperationException
                or Win32Exception)
        {
          
        }
    }
}