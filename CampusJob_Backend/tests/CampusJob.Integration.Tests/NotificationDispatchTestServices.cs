using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Notifications.Commands.BroadcastNotification;
using CampusJob.Application.Features.Notifications.Commands.ClaimNotificationOutbox;
using CampusJob.Application.Features.Notifications.Commands.CompleteNotificationOutbox;
using CampusJob.Application.Features.Notifications.Queries.GetNotificationDispatchCandidates;
using CampusJob.Domain.Entities;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusJob.Integration.Tests;

internal static class NotificationDispatchTestServices
{
    // HTTP/worker behavior tests use isolated InMemory state. Locking and transactions
    // are separately exercised against the production repository on real MySQL.
    public static IServiceCollection AddInMemoryNotificationDispatch(this IServiceCollection services)
    {
        services.AddSingleton<DispatchTestFaults>();
        services.AddScoped<INotificationOutboxRepository, InMemoryOutbox>();
        services.AddScoped<IUnitOfWork, InMemoryUnitOfWork>();
        services.AddScoped<INotificationBroadcastRepository, NotificationRepository>();
        services.AddScoped<BroadcastNotificationHandler>();
        services.AddScoped<ClaimNotificationOutboxHandler>();
        services.AddScoped<CompleteNotificationOutboxHandler>();
        services.AddScoped<RecordNotificationChannelDeliveryHandler>();
        services.AddScoped<GetNotificationDispatchCandidatesHandler>();
        return services;
    }

    private sealed class InMemoryOutbox(CampusJobDbContext db, DispatchTestFaults faults) : INotificationOutboxRepository, IDisposable
    {
        private readonly NotificationOutboxRepository _writes = new(db);
        public Task<bool> AddAsync(Notification notice, NotificationOutbox outbox, CancellationToken cancellationToken = default) => _writes.AddAsync(notice, outbox, cancellationToken);
        public Task<IReadOnlyList<long>> GetDispatchCandidateIdsAsync(DateTime now, int batch, long afterId = 0, CancellationToken cancellationToken = default)
        {
            if (faults.FailScan) throw new InvalidOperationException("Simulated scan failure");
            return _writes.GetDispatchCandidateIdsAsync(now, batch, afterId, cancellationToken);
        }
        public Task<NotificationOutbox?> GetForUpdateAsync(long id, bool skipLocked, CancellationToken cancellationToken = default)
        {
            if (skipLocked && faults.FailClaimId == id || !skipLocked && faults.FailCompletion)
                throw new InvalidOperationException("Simulated transaction failure");
            return db.NotificationOutboxes.SingleOrDefaultAsync(n => n.Id == id, cancellationToken);
        }
        public Task<Notification?> GetNotificationForDispatchAsync(long id, CancellationToken cancellationToken = default) => _writes.GetNotificationForDispatchAsync(id, cancellationToken);
        public void Dispose() => faults.DisposedScopes++;
    }

    private sealed class InMemoryUnitOfWork(CampusJobDbContext db) : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => db.SaveChangesAsync(cancellationToken);
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) { cancellationToken.ThrowIfCancellationRequested(); return Task.CompletedTask; }
        public Task BeginReadCommittedTransactionAsync(CancellationToken cancellationToken = default) => BeginTransactionAsync(cancellationToken);
        public async Task CommitTransactionAsync(CancellationToken cancellationToken = default) => await db.SaveChangesAsync(cancellationToken);
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) { db.ChangeTracker.Clear(); return Task.CompletedTask; }
    }
}

internal sealed class DispatchTestFaults
{
    public bool FailScan;
    public long? FailClaimId;
    public bool FailCompletion;
    public int DisposedScopes;
}
