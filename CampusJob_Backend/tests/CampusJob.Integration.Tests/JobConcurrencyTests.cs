using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Integration.Tests;

public class JobConcurrencyTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Save_ChangesVersionWhilePreservingOriginalToken(bool commitTransaction)
    {
        await using var context = new RecordingContext();
        var job = new Job { Id = 42 };
        context.Attach(job);
        var originalVersion = job.Version;
        job.ManagerModerationStatus = JobManagerModerationStatus.Approved;
        var unitOfWork = new EfUnitOfWork(context);
        using var cancellation = new CancellationTokenSource();

        if (commitTransaction)
            await unitOfWork.CommitTransactionAsync(cancellation.Token);
        else
            await unitOfWork.SaveChangesAsync(cancellation.Token);

        Assert.NotEqual(originalVersion, job.Version);
        var property = context.Entry(job).Property(entity => entity.Version);
        Assert.Equal(originalVersion, property.OriginalValue);
        Assert.True(property.Metadata.IsConcurrencyToken);
        Assert.True(property.IsModified);
        Assert.Equal(cancellation.Token, context.LastSaveToken);
    }

    [Fact]
    public async Task Save_DoesNotChangeVersionOfUnmodifiedJobs()
    {
        await using var context = new RecordingContext();
        var job = new Job { Id = 42 };
        context.Attach(job);
        var version = job.Version;

        await new EfUnitOfWork(context).SaveChangesAsync();

        Assert.Equal(version, job.Version);
        Assert.Equal(EntityState.Unchanged, context.Entry(job).State);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Save_TranslatesDatabaseConcurrencyFailureToConflict(bool commitTransaction)
    {
        await using var context = new RecordingContext { FailWithConflict = true };
        var unitOfWork = new EfUnitOfWork(context);

        var exception = await Assert.ThrowsAsync<AppException>(async () =>
        {
            if (commitTransaction)
                await unitOfWork.CommitTransactionAsync();
            else
                await unitOfWork.SaveChangesAsync();
        });

        Assert.Same(ErrorCode.ConcurrencyConflict, exception.ErrorCode);
        Assert.Equal(ErrorType.Conflict, exception.ErrorCode.Type);
    }

    private sealed class RecordingContext() : CampusJobDbContext(
        new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=localhost;Database=unused;User=test;",
                new MySqlServerVersion(new Version(8, 0, 21)), mysql => mysql.UseNetTopologySuite())
            .Options)
    {
        public bool FailWithConflict { get; init; }
        public CancellationToken LastSaveToken { get; private set; }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            LastSaveToken = cancellationToken;
            if (FailWithConflict)
                throw new DbUpdateConcurrencyException("A different manager saved the job first.");
            return Task.FromResult(1);
        }
    }
}
