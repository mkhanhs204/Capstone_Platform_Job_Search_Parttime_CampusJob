using System.Text.Json;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Applications.Commands.WithdrawApplication;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Events;

namespace CampusJob.Application.Tests;

public class WithdrawApplicationHandlerTests
{
    private static WithdrawApplicationHandler Handler(ApplyForShiftTestStore store) => new(store, store, store, store, store, store);

    [Theory]
    [InlineData(false, "seeker")]
    [InlineData(true, null)]
    public async Task MissingIdentityDoesNotOpenTransaction(bool authenticated, string? id)
    {
        var store = new ApplyForShiftTestStore { IsAuthenticated = authenticated, UserId = id };
        await RejectAsync(store, ErrorCode.AuthenticationRequired);
        Assert.Equal(0, store.Begins);
    }

    [Theory]
    [InlineData(AccountStatus.Blocked)]
    [InlineData(AccountStatus.Suspended)]
    [InlineData(AccountStatus.Deactivated)]
    [InlineData(AccountStatus.PendingVerification)]
    public async Task NonActiveAccountIsRejected(AccountStatus status)
    {
        var store = new ApplyForShiftTestStore();
        store.User!.AccountStatus = status;
        await RejectAsync(store, ErrorCode.AccountBlockedOrInactive);
        Assert.Equal(0, store.Begins);
    }

    [Fact]
    public async Task MissingProfileOrApplicationIsRejectedWithoutSideEffects()
    {
        var missingProfile = new ApplyForShiftTestStore { Profile = null };
        await RejectAsync(missingProfile, ErrorCode.JobSeekerNotFound);
        await RejectAsync(new() { WithdrawalApplication = null }, ErrorCode.ApplicationNotFound);
        var foreign = new ApplyForShiftTestStore();
        foreign.WithdrawalApplication!.JobSeekerId = "other-user";
        await RejectAsync(foreign, ErrorCode.ApplicationNotFound);
    }

    [Theory]
    [InlineData(ApplicationStatus.Offered)]
    [InlineData(ApplicationStatus.Confirmed)]
    [InlineData(ApplicationStatus.Declined)]
    [InlineData(ApplicationStatus.OfferExpired)]
    [InlineData(ApplicationStatus.CancelledConflict)]
    [InlineData(ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.Withdrawn)]
    [InlineData(ApplicationStatus.Completed)]
    [InlineData(ApplicationStatus.NoShow)]
    public async Task OnlyPendingCanBeManuallyWithdrawn(ApplicationStatus status)
    {
        var store = new ApplyForShiftTestStore();
        store.WithdrawalApplication!.MoveToTestStatus(status);
        await RejectAsync(store, ErrorCode.ApplicationInvalidStateTransition);
        Assert.Equal(status, store.WithdrawalApplication!.Status);
        Assert.Equal(1, store.Rollbacks);
    }

    [Fact]
    public async Task WithdrawalUsesSingleClockAndKeepsSnapshot()
    {
        var store = new ApplyForShiftTestStore();
        var result = await Handler(store).HandleAsync(new(42));
        Assert.True(result.IsSuccess);
        var application = store.WithdrawalApplication!;
        Assert.Equal(ApplicationStatus.Withdrawn, application.Status);
        Assert.Equal("MANUAL_WITHDRAWAL", application.StatusReason);
        Assert.Equal("submitted-cv", application.CvSnapshotUrl);
        Assert.Equal(store.Now, application.UpdatedAtUtc);
        Assert.Equal(store.Now, Assert.IsType<ApplicationStatusChangedEvent>(Assert.Single(application.DomainEvents)).OccurredOnUtc);
        var history = Assert.Single(store.Histories);
        Assert.Equal("PENDING", history.OldStatus);
        Assert.Equal("WITHDRAWN", history.NewStatus);
        Assert.Equal("seeker", history.ActorUserId);
        Assert.Equal("MANUAL_WITHDRAWAL", history.ReasonCode);
        Assert.Equal(store.Now, history.CreatedAtUtc);
        Assert.Equal("recruiter", Assert.Single(store.Notifications).UserId);
        var outbox = Assert.Single(store.Outbox);
        Assert.Equal("recruiter", outbox.RecipientUserId);
        Assert.Equal("APP_STATUS:42:WITHDRAWN:recruiter", outbox.EventKey);
        Assert.Equal(NotificationOutboxDeliveryStatus.Pending, outbox.DeliveryStatus);
        Assert.Equal(store.Now, outbox.CreatedAtUtc);
        using var payload = JsonDocument.Parse(outbox.Payload);
        Assert.Equal("MANUAL_WITHDRAWAL", payload.RootElement.GetProperty("reasonCode").GetString());
        Assert.False(payload.RootElement.TryGetProperty("cvSnapshotUrl", out _));
        Assert.Equal(1, store.Commits);
        Assert.Equal(0, store.Rollbacks);
    }

    [Fact]
    public async Task FailurePreservesOriginalErrorAndRollsBackIndependently()
    {
        var failure = new InvalidOperationException("save failed");
        var store = new ApplyForShiftTestStore { CommitError = failure, RollbackFails = true };
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Handler(store).HandleAsync(new(42)));
        Assert.Same(failure, error);
        Assert.Equal(1, store.Rollbacks);
        Assert.False(store.RollbackToken.IsCancellationRequested);
        Assert.Equal(0, store.Commits);
    }

    private static async Task RejectAsync(ApplyForShiftTestStore store, ErrorCode expected)
    {
        var error = await Assert.ThrowsAsync<AppException>(() => Handler(store).HandleAsync(new(42)));
        Assert.Same(expected, error.ErrorCode);
        Assert.Empty(store.Histories);
        Assert.Empty(store.Notifications);
        Assert.Empty(store.Outbox);
        Assert.Equal(0, store.Commits);
    }
}
