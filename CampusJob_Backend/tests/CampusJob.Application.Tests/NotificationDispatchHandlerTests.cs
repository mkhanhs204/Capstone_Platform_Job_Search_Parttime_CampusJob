using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Notifications;
using CampusJob.Application.Features.Notifications.Commands.ClaimNotificationOutbox;
using CampusJob.Application.Features.Notifications.Commands.CompleteNotificationOutbox;
using CampusJob.Application.Features.Notifications.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Application.Tests;

public sealed class NotificationDispatchHandlerTests
{
    private readonly Clock _clock = new();
    private readonly Repository _repository = new();
    private readonly UnitOfWork _unitOfWork = new();
    private ClaimNotificationOutboxHandler Claim() => new(_repository, _unitOfWork, _clock, NullLogger<ClaimNotificationOutboxHandler>.Instance);
    private CompleteNotificationOutboxHandler Complete() => new(_repository, _unitOfWork, _clock, NullLogger<CompleteNotificationOutboxHandler>.Instance);

    [Fact]
    public async Task ClaimCommitsIdentityAndLeaseBeforeReturningDeliveryData()
    {
        var row = _repository.Row!;
        var claim = (await Claim().HandleAsync(new(1))).Value!;
        Assert.Equal(1, _unitOfWork.Commits);
        Assert.Equal(NotificationOutboxDeliveryStatus.Processing, row.DeliveryStatus);
        Assert.Equal(1, row.AttemptCount);
        Assert.Equal(_clock.UtcNow.AddSeconds(120), claim.ClaimedUntilUtc);
        Assert.Equal(row.ClaimToken, claim.ClaimToken);
        Assert.Equal("notification:42", claim.Notification.EventId);
        Assert.Equal("owner", claim.RecipientUserId);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public async Task RetryEligibilityUsesExactDeadlineAndClockAfterLock(long ticks, bool eligible)
    {
        _repository.Row!.DeliveryStatus = NotificationOutboxDeliveryStatus.Failed;
        _repository.Row.NextAttemptAtUtc = _clock.UtcNow;
        _repository.BeforeLock = () => _clock.UtcNow = _clock.UtcNow.AddTicks(ticks);
        Assert.Equal(eligible, (await Claim().HandleAsync(new(1))).Value is not null);
    }

    [Theory]
    [InlineData("sent")]
    [InlineData("legacy")]
    [InlineData("permanent-failure")]
    [InlineData("leased")]
    [InlineData("missing")]
    public async Task IneligibleRowsAreLeftUntouched(string condition)
    {
        var row = _repository.Row!;
        switch (condition)
        {
            case "sent": row.DeliveryStatus = NotificationOutboxDeliveryStatus.Sent; break;
            case "legacy": row.PayloadVersion = 0; break;
            case "permanent-failure": row.DeliveryStatus = NotificationOutboxDeliveryStatus.Failed; row.NextAttemptAtUtc = null; break;
            case "leased": row.DeliveryStatus = NotificationOutboxDeliveryStatus.Processing; row.ClaimToken = "other-worker"; row.ClaimedUntilUtc = _clock.UtcNow.AddSeconds(1); break;
            case "missing": _repository.Row = null; break;
        }
        Assert.Null((await Claim().HandleAsync(new(1))).Value);
        Assert.Equal(0, _unitOfWork.Commits);
        Assert.Equal(1, _unitOfWork.Rollbacks);
    }

    [Fact]
    public async Task ThreeRetriesWaitOneFiveFifteenMinutesThenStop()
    {
        var delays = new[] { 1, 5, 15 };
        for (var attempt = 1; attempt <= 4; attempt++)
        {
            var claim = (await Claim().HandleAsync(new(1))).Value!;
            Assert.Equal(attempt, claim.Attempt);
            Assert.True((await Complete().HandleAsync(new(1, claim.ClaimToken, NotificationDispatchOutcome.TransientFailure))).Value);
            var row = _repository.Row!;
            Assert.Equal(NotificationOutboxDeliveryStatus.Failed, row.DeliveryStatus);
            Assert.Null(row.ClaimToken);
            Assert.Null(row.ClaimedUntilUtc);
            Assert.Equal("REALTIME_DELIVERY_FAILED", row.LastError);
            if (attempt < 4)
            {
                Assert.Equal(_clock.UtcNow.AddMinutes(delays[attempt - 1]), row.NextAttemptAtUtc);
                Assert.Null((await Claim().HandleAsync(new(1))).Value);
                _clock.UtcNow = row.NextAttemptAtUtc!.Value;
            }
            else Assert.Null(row.NextAttemptAtUtc);
        }
        Assert.Null((await Claim().HandleAsync(new(1))).Value);
        Assert.Equal(4, _repository.Row!.AttemptCount);
    }

    [Theory]
    [InlineData(NotificationDispatchOutcome.TimedOut, "DELIVERY_TIMEOUT", true)]
    [InlineData(NotificationDispatchOutcome.PermanentFailure, "REALTIME_DELIVERY_FAILED", false)]
    public async Task FailureClassificationNeverPersistsExceptionText(NotificationDispatchOutcome outcome, string code, bool retry)
    {
        var claim = (await Claim().HandleAsync(new(1))).Value!;
        await Complete().HandleAsync(new(1, claim.ClaimToken, outcome));
        Assert.Equal(code, _repository.Row!.LastError);
        Assert.Equal(retry, _repository.Row.NextAttemptAtUtc.HasValue);
    }

    [Fact]
    public async Task SuccessfulCompletionIsIdempotentAndDoesNotMarkInboxRead()
    {
        var claim = (await Claim().HandleAsync(new(1))).Value!;
        Assert.True((await Complete().HandleAsync(new(1, claim.ClaimToken, NotificationDispatchOutcome.Delivered))).Value);
        var row = _repository.Row!;
        var delivered = row.DeliveredAtUtc;
        _clock.UtcNow = _clock.UtcNow.AddSeconds(1);
        Assert.False((await Complete().HandleAsync(new(1, claim.ClaimToken, NotificationDispatchOutcome.TransientFailure))).Value);
        Assert.Equal(NotificationOutboxDeliveryStatus.Sent, row.DeliveryStatus);
        Assert.Equal(delivered, row.DeliveredAtUtc);
        Assert.False(_repository.Receipt!.IsRead);
    }

    [Fact]
    public async Task ExpiredLeaseSchedulesRecoveryAndRejectsOldCompletionAfterReclaim()
    {
        var old = (await Claim().HandleAsync(new(1, 10))).Value!;
        _clock.UtcNow = old.ClaimedUntilUtc;
        Assert.False((await Complete().HandleAsync(new(1, old.ClaimToken, NotificationDispatchOutcome.Delivered))).Value);
        Assert.Null((await Claim().HandleAsync(new(1, 10))).Value);
        var row = _repository.Row!;
        Assert.Equal("DISPATCH_LEASE_EXPIRED", row.LastError);
        Assert.Equal(1, row.AttemptCount);
        _clock.UtcNow = row.NextAttemptAtUtc!.Value;
        var current = (await Claim().HandleAsync(new(1))).Value!;
        Assert.NotEqual(old.ClaimToken, current.ClaimToken);
        Assert.False((await Complete().HandleAsync(new(1, old.ClaimToken, NotificationDispatchOutcome.Delivered))).Value);
        Assert.Equal(current.ClaimToken, row.ClaimToken);
        Assert.True((await Complete().HandleAsync(new(1, current.ClaimToken, NotificationDispatchOutcome.Delivered))).Value);
    }

    [Fact]
    public async Task CrashDuringLastAttemptCannotCauseAFifthDelivery()
    {
        _repository.Row!.AttemptCount = 3;
        var claim = (await Claim().HandleAsync(new(1))).Value!;
        _clock.UtcNow = claim.ClaimedUntilUtc;
        Assert.Null((await Claim().HandleAsync(new(1))).Value);
        Assert.Null(_repository.Row.NextAttemptAtUtc);
        Assert.Null((await Claim().HandleAsync(new(1))).Value);
        Assert.Equal(4, _repository.Row.AttemptCount);
    }

    [Theory]
    [InlineData("payload")]
    [InlineData("snapshot")]
    [InlineData("missing-link")]
    [InlineData("missing-receipt")]
    [InlineData("wrong-owner")]
    [InlineData("wrong-key")]
    [InlineData("wrong-type")]
    [InlineData("wrong-application")]
    [InlineData("blocked")]
    [InlineData("inconsistent-delivery")]
    public async Task InvalidDataIsTerminalWithoutCreatingOrGuessingNotifications(string problem)
    {
        var row = _repository.Row!;
        switch (problem)
        {
            case "payload": row.Payload = "[]"; break;
            case "snapshot": row.Title = null; break;
            case "missing-link": row.NotificationId = null; break;
            case "missing-receipt": _repository.Receipt = null; break;
            case "wrong-owner": _repository.Receipt!.UserId = "someone-else"; break;
            case "wrong-key": _repository.Receipt!.SourceEventKey = "another-key"; break;
            case "wrong-type": _repository.Receipt!.SourceEventType = "another-type"; break;
            case "wrong-application": _repository.Receipt!.SourceApplicationId = 12; break;
            case "blocked": _repository.Receipt!.User.AccountStatus = AccountStatus.Blocked; break;
            case "inconsistent-delivery": row.DeliveredAtUtc = _clock.UtcNow; break;
        }
        Assert.Null((await Claim().HandleAsync(new(1))).Value);
        Assert.Equal(NotificationOutboxDeliveryStatus.Failed, row.DeliveryStatus);
        Assert.Null(row.NextAttemptAtUtc);
        Assert.Equal(0, row.AttemptCount);
        Assert.NotNull(row.LastError);
    }

    [Fact]
    public async Task TransactionFailureRollsBackAndPropagates()
    {
        _unitOfWork.FailCommit = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => Claim().HandleAsync(new(1)));
        Assert.Equal(1, _unitOfWork.Rollbacks);
    }

    private sealed class Clock : IClock { public DateTime UtcNow { get; set; } = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc); }
    private sealed class UnitOfWork : IUnitOfWork
    {
        public int Commits;
        public int Rollbacks;
        public bool FailCommit;
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) { cancellationToken.ThrowIfCancellationRequested(); return Task.CompletedTask; }
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) { if (FailCommit) throw new InvalidOperationException("Commit failed"); Commits++; return Task.CompletedTask; }
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) { Rollbacks++; return Task.CompletedTask; }
    }
    private sealed class Repository : INotificationOutboxRepository
    {
        public NotificationOutbox? Row;
        public Notification? Receipt;
        public Action? BeforeLock;
        public Repository()
        {
            Receipt = new() { UserId = "owner", NotificationType = "SYSTEM", Title = "Title", Content = "Content",
                User = new() { Id = "owner", AccountStatus = AccountStatus.Active } };
            Row = new() { Id = 1, EventKey = "EVENT:owner", EventType = "TEST", RecipientUserId = "owner", Payload = "{}" };
            NotificationOutboxEvent.Bind(Receipt, Row);
            Receipt.Id = 42; Row.NotificationId = 42; Row.Notification = null;
        }
        public Task<bool> AddAsync(Notification notification, NotificationOutbox outbox, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<long>> GetDispatchCandidateIdsAsync(DateTime nowUtc, int batchSize, long afterId = 0, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<NotificationOutbox?> GetForUpdateAsync(long id, bool skipLocked, CancellationToken cancellationToken = default) { BeforeLock?.Invoke(); return Task.FromResult(Row); }
        public Task<Notification?> GetNotificationForDispatchAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult(Receipt);
    }
}
