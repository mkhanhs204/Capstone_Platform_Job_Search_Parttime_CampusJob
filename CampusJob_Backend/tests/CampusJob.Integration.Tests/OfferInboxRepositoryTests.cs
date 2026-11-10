using System.Data;
using System.Data.Common;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CampusJob.Integration.Tests;

public class OfferInboxRepositoryTests
{
    [Fact]
    public async Task TranslatesOwnerHistoryConflictAndPagingToTwoBoundedMySqlQueries()
    {
        var capture = new Capture();
        await using var context = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=localhost;Database=unused;Uid=test;", new MySqlServerVersion(new Version(8, 0, 21)), mysql => mysql.UseNetTopologySuite())
            .AddInterceptors(new Offline(), capture).Options);
        var result = await new ApplicationRepository(context).GetMyOffersPagedAsync("seeker", ApplicationStatus.Offered, 2, 10);
        Assert.Equal(2, capture.Commands.Count);
        Assert.Contains("COUNT(*)", capture.Commands[0].Sql);
        var page = capture.Commands[1];
        Assert.Contains("application_status_history", page.Sql);
        Assert.Contains("EXISTS", page.Sql);
        // Confirmed conflicts are loaded in an additional bounded query only for a nonempty page.
        Assert.Contains("ORDER BY", page.Sql);
        Assert.Contains("LIMIT", page.Sql);
        Assert.Contains("OFFSET", page.Sql);
        Assert.Contains("offered_at", page.Sql);
        Assert.Contains("recruiter", page.Sql);
        Assert.Contains("company_name", page.Sql);
        Assert.Contains("seeker", page.Parameters);
        Assert.Contains(10, page.Parameters);
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Empty(result.Items);
    }

    private sealed class Offline : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData data,
            InterceptionResult result, CancellationToken token = default) => ValueTask.FromResult(InterceptionResult.Suppress());
    }
    private sealed class Capture : DbCommandInterceptor
    {
        public List<(string Sql, object?[] Parameters)> Commands { get; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData data,
            InterceptionResult<DbDataReader> result, CancellationToken token = default)
        {
            Commands.Add((command.CommandText, command.Parameters.Cast<DbParameter>().Select(parameter => parameter.Value).ToArray()));
            var table = new DataTable();
            if (command.CommandText.Contains("COUNT(*)")) { table.Columns.Add("Count", typeof(int)); table.Rows.Add(0); }
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(table.CreateDataReader()));
        }
    }
}
