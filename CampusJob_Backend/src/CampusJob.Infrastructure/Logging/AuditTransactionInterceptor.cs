using System.Data.Common;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CampusJob.Infrastructure.Logging;

public sealed class AuditTransactionInterceptor : DbTransactionInterceptor
{
    public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default) =>
        eventData.Context is CampusJobDbContext context ? context.CommitAuditsAsync(eventData.TransactionId) : Task.CompletedTask;
    public override void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData)
    {
        if (eventData.Context is CampusJobDbContext context) context.CommitAuditsAsync(eventData.TransactionId).GetAwaiter().GetResult();
    }
    public override Task TransactionRolledBackAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is CampusJobDbContext context) context.DiscardAudits(eventData.TransactionId);
        return Task.CompletedTask;
    }
    public override void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData)
    {
        if (eventData.Context is CampusJobDbContext context) context.DiscardAudits(eventData.TransactionId);
    }
    public override Task TransactionFailedAsync(DbTransaction transaction, TransactionErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is CampusJobDbContext context) context.DiscardAudits(eventData.TransactionId);
        return Task.CompletedTask;
    }
}
