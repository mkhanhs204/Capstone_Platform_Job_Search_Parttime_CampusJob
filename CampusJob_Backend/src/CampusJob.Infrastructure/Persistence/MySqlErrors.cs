using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace CampusJob.Infrastructure.Persistence;

internal static class MySqlErrors
{
    public const int LockWaitTimeout = 1205;
    public const int Deadlock = 1213;

    /// <summary>
    /// Finds the MySQL error number behind the EF Core wrappers. Without EnableRetryOnFailure, Pomelo reports
    /// transient errors as InvalidOperationException, around DbUpdateException when they come from a save.
    /// </summary>
    public static int? GetNumber(Exception error)
    {
        var cause = error is InvalidOperationException { InnerException: { } transient } ? transient : error;
        if (cause is DbUpdateException { InnerException: { } update }) cause = update;
        return (cause as MySqlException)?.Number;
    }
}
