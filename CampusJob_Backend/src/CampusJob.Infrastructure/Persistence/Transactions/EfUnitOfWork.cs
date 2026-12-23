using CampusJob.Application.Abstractions.Persistence;
using Microsoft.EntityFrameworkCore.Storage;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Common;
using CampusJob.Domain.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace CampusJob.Infrastructure.Persistence.Transactions;

public class EfUnitOfWork : IUnitOfWork
{
    private readonly CampusJobDbContext _dbContext;
    private IDbContextTransaction? _currentTransaction;
    private readonly AiModerationWarnings _warnings;

    public EfUnitOfWork(CampusJobDbContext dbContext, IServiceScopeFactory? scopeFactory = null)
    {
        _dbContext = dbContext;
        _warnings = new AiModerationWarnings(dbContext, scopeFactory);
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var pending = new List<(BaseEntity<long> Content, AiModerationWarning Warning)>();
        foreach (var entry in _dbContext.ChangeTracker.Entries<BaseEntity<long>>())
        {
            if (entry.Entity is Job job && entry.State == EntityState.Modified)
                job.Version = Guid.NewGuid();
            if (entry.Entity is (Job or Post) && entry.State is (EntityState.Added or EntityState.Modified)
                && entry.Entity.DomainEvents.OfType<AiModerationWarning>().FirstOrDefault() is { } warning)
                pending.Add((entry.Entity, warning));
        }

        try
        {
            if (pending.Count == 0)
                return await _dbContext.SaveChangesAsync(cancellationToken);

            // New posts and jobs get their ID on the first flush. Keep both flushes atomic.
            await using var owned = _currentTransaction is null && _dbContext.Database.IsRelational()
                ? await _dbContext.Database.BeginTransactionAsync(cancellationToken) : null;
            var written = await _dbContext.SaveChangesAsync(cancellationToken);
            foreach (var (content, warning) in pending)
            {
                await _warnings.StageAsync(content, warning, cancellationToken);
                content.RemoveDomainEvent(warning);
            }
            written += await _dbContext.SaveChangesAsync(cancellationToken);
            if (owned is not null)
                await owned.CommitAsync(cancellationToken);
            if (_currentTransaction is null)
                await _warnings.PublishAsync();
            return written;
        }
        catch (DbUpdateConcurrencyException ex) when (ex.Entries.Any(entry => entry.Entity is Domain.Entities.Application))
        {
            throw new AppException(ErrorCode.ApplicationConcurrencyConflict);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new AppException(ErrorCode.ConcurrencyConflict);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is MySqlException { Number: 1062 } notificationDuplicate &&
            (notificationDuplicate.Message.Contains("uq_notification_source_event", StringComparison.OrdinalIgnoreCase)
                || notificationDuplicate.Message.Contains("IX_notification_outbox_event_key", StringComparison.OrdinalIgnoreCase)))
        {
            // Never swallow a duplicate after other business mutations have been staged.
            // The caller must roll back the transaction and retry from fresh state.
            throw new AppException(ErrorCode.NotificationEventConflict);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is MySqlException { Number: 1062 } duplicate &&
            duplicate.Message.Contains("uq_app_jobseeker_shift", StringComparison.OrdinalIgnoreCase))
        {
            throw new AppException(ErrorCode.ApplicationAlreadyExists);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is MySqlException { Number: 1062 } duplicate &&
            duplicate.Message.Contains("IX_users_google_subject", StringComparison.OrdinalIgnoreCase))
        {
            throw new AppException(ErrorCode.GoogleAccountAlreadyLinked);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is MySqlException { Number: 1062 } duplicate &&
            duplicate.Message.Contains("IX_users_email", StringComparison.OrdinalIgnoreCase))
        {
            throw new AppException(ErrorCode.EmailAlreadyExists);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is MySqlException { Number: 1062 } duplicate &&
            duplicate.Message.Contains("IX_users_username", StringComparison.OrdinalIgnoreCase))
        {
            throw new AppException(ErrorCode.UsernameAlreadyExists);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is MySqlException { Number: 1062 } duplicate &&
            duplicate.Message.Contains("IX_users_phone_number", StringComparison.OrdinalIgnoreCase))
        {
            throw new AppException(ErrorCode.PhoneAlreadyExists);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is MySqlException { Number: 1062 } mysql &&
            mysql.Message.Contains("ux_backup_name", StringComparison.OrdinalIgnoreCase))
        {
            throw new AppException(ErrorCode.BackupNameAlreadyExists);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is MySqlException { Number: 1062 } &&
            ex.Entries.Any(entry => entry.Entity is SavedJob || entry.Entity is PaymentEvent))
        {
            throw new AppException(ErrorCode.ConcurrencyConflict);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is MySqlException { Number: 1213 })
        {
            throw new AppException(ErrorCode.ConcurrencyConflict);
        }
        finally
        {
            if (_currentTransaction is null)
                _warnings.Clear();
        }
    }

    public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentTransaction != null) return;
        _currentTransaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
    }

    public async Task BeginReadCommittedTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentTransaction is not null) throw new InvalidOperationException("Offer transactions cannot be nested.");
        _currentTransaction = await _dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
    }

    public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            if (_currentTransaction != null)
            {
                await _currentTransaction.CommitAsync(cancellationToken);
                await _warnings.PublishAsync();
            }
        }
        finally
        {
            _warnings.Clear();
            if (_currentTransaction != null)
            {
                await _currentTransaction.DisposeAsync();
                _currentTransaction = null;
            }
        }
    }

    public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        _warnings.Clear();
        try
        {
            if (_currentTransaction != null)
            {
                await _currentTransaction.RollbackAsync(cancellationToken);
            }
        }
        finally
        {
            if (_currentTransaction != null)
            {
                await _currentTransaction.DisposeAsync();
                _currentTransaction = null;
            }
        }
    }
}
