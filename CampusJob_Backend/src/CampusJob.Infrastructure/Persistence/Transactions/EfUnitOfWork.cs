using CampusJob.Application.Abstractions.Persistence;
using Microsoft.EntityFrameworkCore.Storage;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace CampusJob.Infrastructure.Persistence.Transactions;

public class EfUnitOfWork : IUnitOfWork
{
    private readonly CampusJobDbContext _dbContext;
    private IDbContextTransaction? _currentTransaction;

    public EfUnitOfWork(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var modifiedJobs = _dbContext.ChangeTracker.Entries<Job>()
            .Where(entry => entry.State == EntityState.Modified)
            .ToList();

        foreach (var entry in modifiedJobs)
        {
            entry.Property(job => job.Version).CurrentValue = Guid.NewGuid();
        }

        try
        {
            return await _dbContext.SaveChangesAsync(cancellationToken);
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

    public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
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
