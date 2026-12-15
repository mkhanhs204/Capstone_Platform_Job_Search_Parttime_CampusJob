using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CampusJob.Infrastructure.Persistence.Transactions;

/// <summary>
/// Ensures every MySQL session opened by EF Core uses UTC (+00:00) so
/// TIMESTAMP / CURRENT_TIMESTAMP columns match DateTime.UtcNow consistently
/// across both local Windows and Docker/AWS environments.
/// </summary>
public sealed class UtcSessionTimeZoneInterceptor : DbConnectionInterceptor
{
    private const string SetUtcSql = "SET SESSION time_zone = '+00:00';";

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = connection.CreateCommand();
        command.CommandText = SetUtcSql;
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SetUtcSql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
