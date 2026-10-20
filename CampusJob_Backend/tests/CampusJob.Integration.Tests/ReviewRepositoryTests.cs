using System.Data;
using System.Data.Common;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CampusJob.Integration.Tests;

public class ReviewRepositoryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetReviews_TranslatesToBoundedOrderedMySqlQuery(bool filtered)
    {
        var database = new OfflineDatabase();
        var capture = new CaptureCommand();
        var options = new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=localhost;Database=unused;User=test;",
                new MySqlServerVersion(new Version(8, 0, 21)), mysql => mysql.UseNetTopologySuite())
            .AddInterceptors(database, capture)
            .Options;
        await using var context = new CampusJobDbContext(options);
        using var cancellation = new CancellationTokenSource();

        var rows = await new ReviewRepository(context).GetReviewsAsync(
            filtered ? 100 : null, 11, filtered ? 2 : null, filtered ? true : null,
            filtered ? "recruiter-1" : null, filtered ? "student-1" : null,
            filtered ? 42 : null, cancellation.Token);

        Assert.Empty(rows);
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Equal(1, capture.Executions);
        Assert.Contains("ORDER BY", capture.Sql);
        Assert.Contains("DESC", capture.Sql);
        Assert.Contains("LIMIT", capture.Sql);
        Assert.Contains("LEFT JOIN", capture.Sql);
        Assert.Contains("`applications`", capture.Sql);
        Assert.Contains("`jobs`", capture.Sql);
        Assert.Equal(cancellation.Token, capture.Token);
        Assert.Contains(capture.Parameters, parameter => Equals(parameter.Value, 11));

        if (filtered)
        {
            Assert.Contains("WHERE", capture.Sql);
            Assert.Contains("<", capture.Sql);
            Assert.Contains(capture.Parameters, parameter => Equals(parameter.Value, 100L));
            Assert.Contains(capture.Parameters, parameter => Equals(parameter.Value, 2));
            Assert.Contains(capture.Parameters, parameter => Equals(parameter.Value, true));
            Assert.Contains(capture.Parameters, parameter => Equals(parameter.Value, "recruiter-1"));
            Assert.Contains(capture.Parameters, parameter => Equals(parameter.Value, "student-1"));
            Assert.Contains(capture.Parameters, parameter => Equals(parameter.Value, 42L));
        }
        else
        {
            Assert.DoesNotContain("WHERE", capture.Sql);
        }
    }

    // Exercise the real MySQL query translator without opening a database connection.
    private sealed class OfflineDatabase : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class CaptureCommand : DbCommandInterceptor
    {
        public int Executions { get; private set; }
        public string Sql { get; private set; } = string.Empty;
        public List<(string Name, object? Value)> Parameters { get; private set; } = [];
        public CancellationToken Token { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Executions++;
            Sql = command.CommandText;
            Parameters = command.Parameters.Cast<DbParameter>()
                .Select(parameter => (parameter.ParameterName, parameter.Value)).ToList();
            Token = cancellationToken;
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(
                new DataTable().CreateDataReader()));
        }
    }
}
