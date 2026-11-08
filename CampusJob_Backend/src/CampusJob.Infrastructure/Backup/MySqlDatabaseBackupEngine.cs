using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.BackupAndRestore.Commands.CreateBackup;
using CampusJob.Application.Common.Exceptions;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Infrastructure.Backup
{
    public sealed class MySqlDatabaseBackupEngine(IOptions<BackupOption> options, ILogger<MySqlDatabaseBackupEngine> logger) : IDatabaseBackupEngine
    {
        public bool IsEnabled => options.Value.Enabled;

        public async Task<BackupArtifact> CreateAsync(long backupId, string executionToken, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsEnabled)
                throw new AppException(ErrorCode.BackupUnavailable);
            if (backupId <= 0 ||
           !Guid.TryParseExact(executionToken, "N", out _))
            {
                throw new ArgumentException(
                    "Invalid backup ID or execution token.");
            }
            var settings = options.Value;
            var directory = Path.GetFullPath(settings.StorageDirectory);
            Directory.CreateDirectory(directory);
            var key = $"backup-{backupId}-{executionToken}.sql.gz";
            var destination = Path.Combine(directory, key);
            var partial = destination + ".partial";
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(settings.TimeoutMinutes));
            var token = timeout.Token;
            var start = new ProcessStartInfo(settings.MySqlDumpPath)
            {

                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            start.ArgumentList.Add(
           $"--defaults-file={settings.CredentialsFile}");
            start.Environment["MYSQL_TEST_LOGIN_FILE"] = Path.Combine(
                Path.GetTempPath(), $"campusjob-no-login-{Guid.NewGuid():N}.cnf");
            start.Environment.Remove("MYSQL_PWD");
            foreach (var argument in new[]
         {
            "--single-transaction",
            "--quick",
            "--hex-blob",
            "--no-tablespaces",
            "--routines",
            "--events",
            "--triggers",
            "--default-character-set=utf8mb4",
            "--set-gtid-purged=OFF",
            settings.DatabaseName
        })
            {
                start.ArgumentList.Add(argument);
            }
            using var process = new Process { StartInfo = start };

            var started = false;
            var createdPartial = false;
            Task? errors = null;
            try
            {
                await using (var output = new FileStream(
                    partial,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    65536,
                    useAsync: true))
                {
                    createdPartial = true;

                    token.ThrowIfCancellationRequested();
                    started = process.Start();

                    if (!started)
                    {
                        throw new InvalidOperationException(
                            "Could not start mysqldump.");
                    }

                    using var killOnCancel =
                        token.Register(() => Kill(process));

                    // Đọc stderr đồng thời để tiến trình không bị nghẽn.
                    // Không lưu nội dung stderr vào dữ liệu trả cho client.
                    errors = process.StandardError.BaseStream
                        .CopyToAsync(Stream.Null);

                    var firstByte = new byte[1];
                    var sqlLength = await process.StandardOutput.BaseStream.ReadAsync(firstByte, token);
                    await using (var gzip = new GZipStream(
                        output,
                        CompressionLevel.Fastest,
                        leaveOpen: true))
                    {
                        if (sqlLength > 0)
                            await gzip.WriteAsync(firstByte.AsMemory(0, sqlLength), token);
                        await process.StandardOutput.BaseStream
                            .CopyToAsync(gzip, token);
                    }

                    await process.WaitForExitAsync(token);
                    await errors.WaitAsync(token);

                    token.ThrowIfCancellationRequested();

                    if (process.ExitCode != 0)
                    {
                        throw new InvalidOperationException(
                            $"mysqldump failed with exit code {process.ExitCode}.");
                    }

                    if (sqlLength == 0)
                        throw new InvalidDataException("mysqldump produced no SQL.");
                }

                // File gzip đã đóng trước khi tính dung lượng và checksum.
                string hash;
                long size;

                await using (var input = File.OpenRead(partial))
                {
                    size = input.Length;

                    hash = Convert.ToHexString(
                        await SHA256.HashDataAsync(input, token))
                        .ToLowerInvariant();
                }

                token.ThrowIfCancellationRequested();

                File.Move(partial, destination);

                return new BackupArtifact(key, size, hash);
            }
            catch (OperationCanceledException ex)
                when (timeout.IsCancellationRequested &&
                      !cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException(
                    "Backup exceeded its configured timeout.", ex);
            }
            finally
            {
                if (started)
                {
                    Kill(process);

                    try
                    {
                        await process.WaitForExitAsync()
                            .WaitAsync(TimeSpan.FromSeconds(5));

                        if (errors is not null)
                        {
                            await errors.WaitAsync(
                                TimeSpan.FromSeconds(5));
                        }
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(
                            ex,
                            "Could not finish process cleanup for backup {Id}.",
                            backupId);
                    }
                }

                if (createdPartial)
                {
                    try
                    {
                        File.Delete(partial);
                    }
                    catch (Exception ex)
                        when (ex is IOException or UnauthorizedAccessException)
                    {
                        logger.LogWarning(
                            ex,
                            "Could not remove partial file for backup {Id}.",
                            backupId);
                    }
                }
            }
        }
        private static void Kill(Process process)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch (Exception ex)
                when (ex is InvalidOperationException or Win32Exception)
            {
                // Tiến trình có thể đã thoát trong lúc kiểm tra.
            }
        }
    }
}
