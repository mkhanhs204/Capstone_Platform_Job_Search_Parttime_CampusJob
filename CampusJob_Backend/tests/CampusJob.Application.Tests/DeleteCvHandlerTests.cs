using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.Commands.DeleteCv;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Application.Tests;

public class DeleteCvHandlerTests
{
    private static readonly DateTime Now = new(2026, 10, 24, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Delete_ShouldRemoveCvFromProfileAndRepositoryAndCommitTransactionWithoutTouchingSnapshotOrOtherProfileData()
    {
        var fixture = new Fixture();
        var profile = fixture.Profile!;
        var existingCv = profile.JobSeekerCv!;
        var snapshot = new CampusJob.Domain.Entities.Application { CvSnapshotUrl = "historical-cv-snapshot" };
        profile.Applications.Add(snapshot);

        var result = await fixture.Handler().HandleAsync(new DeleteCvCommand());

        Assert.True(result.IsSuccess);
        Assert.Null(profile.JobSeekerCv);
        Assert.Same(existingCv, fixture.RemovedCv);
        Assert.Equal("intro", profile.SelfIntroduction);
        Assert.Equal(ProfileVisibility.Public, profile.ProfileVisibility);
        Assert.Equal(Now.AddDays(-1), profile.PublishedAtUtc);
        Assert.Equal("historical-cv-snapshot", snapshot.CvSnapshotUrl);
        Assert.Equal(new[] { "begin", "lock:owner", "remove:10", "save", "commit" }, fixture.Events);
    }

    [Theory]
    [InlineData(false, "owner")]
    [InlineData(true, null)]
    [InlineData(true, " ")]
    public async Task Delete_ShouldCheckIdentityBeforeDependencies(bool authenticated, string? id)
    {
        var fixture = new Fixture();
        var error = await Assert.ThrowsAsync<AppException>(() => fixture.Handler(new User(id, authenticated))
            .HandleAsync(new DeleteCvCommand()));

        Assert.Same(ErrorCode.AuthenticationRequired, error.ErrorCode);
        Assert.Empty(fixture.Events);
    }

    [Fact]
    public async Task Delete_ShouldThrowJobSeekerNotFoundWhenProfileMissing()
    {
        var fixture = new Fixture { Profile = null };

        var error = await Assert.ThrowsAsync<AppException>(() => fixture.Handler().HandleAsync(new DeleteCvCommand()));

        Assert.Same(ErrorCode.JobSeekerNotFound, error.ErrorCode);
        Assert.Equal(new[] { "begin", "lock:owner", "rollback" }, fixture.Events);
    }

    [Fact]
    public async Task Delete_ShouldThrowCvNotFoundWhenCvMissing()
    {
        var fixture = new Fixture();
        fixture.Profile!.JobSeekerCv = null;

        var error = await Assert.ThrowsAsync<AppException>(() => fixture.Handler().HandleAsync(new DeleteCvCommand()));

        Assert.Same(ErrorCode.CvNotFound, error.ErrorCode);
        Assert.Equal(new[] { "begin", "lock:owner", "rollback" }, fixture.Events);
        Assert.Null(fixture.RemovedCv);
    }

    [Theory]
    [InlineData("begin")]
    [InlineData("lock")]
    [InlineData("save")]
    [InlineData("commit")]
    public async Task Delete_ShouldRollbackOnFailure(string failure)
    {
        var fixture = new Fixture { Failure = failure };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Handler().HandleAsync(new DeleteCvCommand()));
        Assert.Equal(failure + " failed", error.Message);

        if (failure is "lock" or "save" or "commit")
        {
            Assert.Contains("rollback", fixture.Events);
            Assert.NotNull(fixture.Profile?.JobSeekerCv);
            Assert.Equal("old-resource", fixture.Profile!.JobSeekerCv!.FileUrl);
        }
    }

    [Theory]
    [InlineData("rollback")]
    public async Task RecoveryFailure_ShouldNotHideOriginalError(string failure)
    {
        var fixture = new Fixture { Failure = "save", RecoveryFailure = failure };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Handler().HandleAsync(new DeleteCvCommand()));
        Assert.Equal("save failed", error.Message);
    }

    [Fact]
    public async Task CancelledSave_ShouldUseIndependentRecoveryToken()
    {
        using var cancellation = new CancellationTokenSource();
        var fixture = new Fixture { CancelOnSave = cancellation };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Handler().HandleAsync(new DeleteCvCommand(), cancellation.Token));

        Assert.False(fixture.RecoveryTokenWasCancelled);
        Assert.NotNull(fixture.Profile?.JobSeekerCv);
        Assert.Equal("old-resource", fixture.Profile!.JobSeekerCv!.FileUrl);
        Assert.Contains("rollback", fixture.Events);
    }

    [Fact]
    public async Task CancellationBeforeStart_ShouldNotTouchDependencies()
    {
        var fixture = new Fixture();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Handler().HandleAsync(new DeleteCvCommand(), cancellation.Token));

        Assert.Empty(fixture.Events);
    }

    private sealed record User(string? UserId = "owner", bool IsAuthenticated = true) : ICurrentUser
    {
        public string? Email => null;
        public string? Role => "JOBSEEKER";
    }

    private sealed class Fixture : IJobSeekerCvRepository, IUnitOfWork
    {
        public JobSeeker? Profile { get; set; } = new()
        {
            Id = "owner",
            SelfIntroduction = "intro",
            ProfileVisibility = ProfileVisibility.Public,
            PublishedAtUtc = Now.AddDays(-1)
        };

        public JobSeekerCv? RemovedCv { get; private set; }
        public string? Failure { get; set; }
        public string? RecoveryFailure { get; set; }
        public CancellationTokenSource? CancelOnSave { get; set; }
        public bool RecoveryTokenWasCancelled { get; private set; }
        public List<string> Events { get; } = [];

        private JobSeekerCv? _originalCv;

        public Fixture()
        {
            var cv = Profile!.SetCurrentCv("old-resource", "old.pdf", Now.AddDays(-1));
            cv.Id = 10;
        }

        public DeleteCvHandler Handler(ICurrentUser? user = null) =>
            new(user ?? new User(), this, this, NullLogger<DeleteCvHandler>.Instance);

        private void Fail(string operation)
        {
            Events.Add(operation);
            if (Failure == operation || RecoveryFailure == operation)
                throw new InvalidOperationException(operation + " failed");
        }

        public Task<JobSeeker?> GetForReadAsync(string id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<JobSeeker?> GetForUpdateAsync(string id, CancellationToken cancellationToken = default)
        {
            Fail("lock");
            Events[^1] = "lock:" + id;
            return Task.FromResult(Profile);
        }

        public void Remove(JobSeekerCv cv)
        {
            RemovedCv = cv;
            Events.Add("remove:" + cv.Id);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default)
        {
            Fail("begin");
            _originalCv = Profile?.JobSeekerCv;
            return Task.CompletedTask;
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Fail("save");
            CancelOnSave?.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(1);
        }

        public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        {
            Fail("commit");
            return Task.CompletedTask;
        }

        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        {
            RecoveryTokenWasCancelled |= cancellationToken.IsCancellationRequested;
            Fail("rollback");
            if (Profile is not null)
            {
                Profile.JobSeekerCv = _originalCv;
            }
            return Task.CompletedTask;
        }
    }
}
