using CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupsHistory;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetRestoresHistory;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence.Repositories;

namespace CampusJob.Integration.Tests;

public sealed class BackupHistoryRepositoryTranslationTests
{
    [Fact]
    public async Task BackupQueries_TranslateToBoundedMySqlQueriesWithNormalizedUtcFilters()
    {
        var capture = new ListFilteringRepositoryTests.CaptureCommand();
        await using var context = ListFilteringRepositoryTests.CreateContext(capture);
        var repository = new BackupRestoreHistoryRepository(context);
        var from = new DateTimeOffset(2026, 10, 22, 7, 0, 0, TimeSpan.FromHours(7));
        await repository.GetBackupsAsync(new GetBackupsQuery
        {
            AfterId = 100, Limit = 10, Search = " daily ", Status = BackupRecordStatus.Completed,
            FromUtc = from, ToUtc = from.AddDays(1)
        });

        Assert.Equal(1, capture.Executions);
        Assert.Contains("backup_records", capture.Sql);
        Assert.Contains("ORDER BY", capture.Sql);
        Assert.Contains("DESC", capture.Sql);
        Assert.Contains("LIMIT", capture.Sql);
        Assert.DoesNotContain("OFFSET", capture.Sql);
        Assert.Contains(">=", capture.Sql);
        Assert.Contains("<", capture.Sql);
        Assert.Contains(100L, capture.Parameters);
        Assert.Contains(11, capture.Parameters);
        Assert.Contains("COMPLETED", capture.Parameters);
        Assert.Contains(from.UtcDateTime, capture.Parameters);
        Assert.Contains(from.AddDays(1).UtcDateTime, capture.Parameters);
        Assert.Contains(capture.Parameters, value => value is string text && text.Contains("daily") && !text.Contains(" daily "));
        Assert.Empty(context.ChangeTracker.Entries());

        Assert.Null(await repository.GetBackupAsync(42));
        Assert.Equal(2, capture.Executions);
        Assert.Contains("WHERE", capture.Sql);
        Assert.Contains("LIMIT", capture.Sql);
        Assert.Contains(42L, capture.Parameters);
    }

    [Fact]
    public async Task RestoreQueries_TranslateToSingleMySqlJoinWithServerSideFilteringAndPaging()
    {
        var capture = new ListFilteringRepositoryTests.CaptureCommand();
        await using var context = ListFilteringRepositoryTests.CreateContext(capture);
        var repository = new BackupRestoreHistoryRepository(context);
        var from = new DateTimeOffset(2026, 10, 22, 0, 0, 0, TimeSpan.Zero);
        await repository.GetRestoresAsync(new GetRestoresQuery
        {
            AfterId = 100, Limit = 10, BackupId = 42, Status = RestoreHistoryStatus.Completed,
            FromUtc = from, ToUtc = from.AddDays(1)
        });

        Assert.Equal(1, capture.Executions);
        Assert.Contains("restore_history", capture.Sql);
        Assert.Contains("JOIN", capture.Sql);
        Assert.Contains("requested_at", capture.Sql);
        Assert.Contains("backup_name", capture.Sql);
        Assert.Contains("ORDER BY", capture.Sql);
        Assert.Contains("LIMIT", capture.Sql);
        Assert.DoesNotContain("OFFSET", capture.Sql);
        Assert.Contains(100L, capture.Parameters);
        Assert.Contains(42L, capture.Parameters);
        Assert.Contains(11, capture.Parameters);
        Assert.Contains("COMPLETED", capture.Parameters);
        Assert.Contains(from.UtcDateTime, capture.Parameters);
        Assert.Contains(from.AddDays(1).UtcDateTime, capture.Parameters);
        Assert.Empty(context.ChangeTracker.Entries());

        Assert.Null(await repository.GetRestoreAsync(7));
        Assert.Equal(2, capture.Executions);
        Assert.Contains("JOIN", capture.Sql);
        Assert.Contains(7L, capture.Parameters);
    }
}
