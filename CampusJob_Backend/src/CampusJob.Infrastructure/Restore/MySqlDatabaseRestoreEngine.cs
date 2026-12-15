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

    // schema.sql is a supported source and does not create EF's migration bookkeeping table.
    // Keep one statement per line so mysql's line number identifies the failing table.
    private static readonly string[] RequiredTables = ["roles", "users", "jobs", "backup_records", "restore_history"];
    private static readonly string VerificationSql = string.Join("\n",
        RequiredTables.Select(table => $"SELECT 1 FROM `{table}` LIMIT 0;"));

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
                RestoreStage.Create,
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
                    RestoreStage.Import,
                    targetDatabase,
                    gzip,
                    token);
            }
            await ExecuteSqlAsync(RestoreStage.Verify, targetDatabase, VerificationSql, token);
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
        RestoreStage stage,
        string? database,
        string sql,
        CancellationToken token)
    {
        await using var input = new MemoryStream(
            Encoding.UTF8.GetBytes(sql));

        await RunMysqlAsync(stage, database, input, token);
    }

    private async Task RunMysqlAsync(
        RestoreStage stage,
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
        Task<MySqlDiagnostic> stderr = Task.FromResult(default(MySqlDiagnostic));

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

            stderr = ReadDiagnosticAsync(process.StandardError);

            IOException? writeFailure = null;
            try
            {
                await input.CopyToAsync(process.StandardInput.BaseStream, token);
            }
            catch (IOException ex)
            {
                // mysql can close stdin before the entire dump is written. Prefer its exit diagnostic.
                writeFailure = ex;
            }
            finally
            {
                try { process.StandardInput.Close(); }
                catch (IOException ex) { writeFailure ??= ex; }
            }

            await process.WaitForExitAsync(token);

            await Task.WhenAll(stdout, stderr)
                .WaitAsync(token);

            token.ThrowIfCancellationRequested();

            if (process.ExitCode != 0 || writeFailure is not null)
            {
                var diagnostic = await stderr;
                var table = stage == RestoreStage.Verify && diagnostic.Line is int line
                    && line > 0 && line <= RequiredTables.Length ? RequiredTables[line - 1] : null;
                throw new MySqlRestoreException(stage, process.ExitCode, diagnostic, table);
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

    // Drain to EOF, retaining only a bounded prefix. SQL, credentials and paths must not enter logs.
    internal static async Task<MySqlDiagnostic> ReadDiagnosticAsync(TextReader reader)
    {
        const int limit = 8192;
        var buffer = new char[1024];
        var prefix = new StringBuilder();
        int count;
        while ((count = await reader.ReadAsync(buffer.AsMemory())) > 0)
        {
            if (prefix.Length < limit)
                prefix.Append(buffer, 0, Math.Min(count, limit - prefix.Length));
        }

        var match = Regex.Match(prefix.ToString(),
            @"^ERROR ([0-9]{3,5})(?: \(([0-9A-Z]{5})\))?(?: at line ([0-9]{1,10}))?:",
            RegexOptions.Multiline | RegexOptions.CultureInvariant);
        return new MySqlDiagnostic(
            int.TryParse(match.Groups[1].Value, out var number) ? number : null,
            match.Groups[2].Success ? match.Groups[2].Value : null,
            int.TryParse(match.Groups[3].Value, out var line) ? line : null);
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
