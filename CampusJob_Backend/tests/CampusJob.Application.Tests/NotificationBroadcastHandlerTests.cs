using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Notifications.Commands.BroadcastNotification;
using CampusJob.Application.Features.Notifications.DTOs;
using CampusJob.Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Application.Tests;

public sealed class NotificationBroadcastHandlerTests
{
    private readonly Repository _repository = new();
    private readonly UnitOfWork _unitOfWork = new();
    private readonly Notifier _notifier = new();
    private readonly Identity _user = new();
    private static readonly DateTime Now = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);
    private BroadcastNotificationHandler Handler() => new(_repository, _unitOfWork, _user, new Clock(), _notifier, NullLogger<BroadcastNotificationHandler>.Instance);

    [Fact]
    public async Task SavesBeforeSendingAndReusesPersistedIds()
    {
        _unitOfWork.Save = () => { for (var i = 0; i < _repository.Items.Count; i++) _repository.Items[i].Id = i + 1; };
        _notifier.BeforeSend = () => Assert.Equal(1, _unitOfWork.Saves);
        var result = await Handler().HandleAsync(new(" Announcement ", " Content ", " system ", " recruiter "));
        Assert.True(result.IsSuccess);
        Assert.Equal("RECRUITER", _repository.Role);
        Assert.Equal("admin", _repository.Excluded);
        Assert.Equal(2, result.Value.TotalSent);
        Assert.Equal("Announcement", result.Value.Title);
        Assert.Equal(Now, result.Value.CreatedAtUtc);
        Assert.Equal(new[] { "recipient-a", "recipient-b" }, _notifier.Sent.Select(n => n.User));
        Assert.Equal(new[] { "notification:1", "notification:2" }, _notifier.Sent.Select(n => n.Event.EventId));
        Assert.All(_notifier.Sent, n => Assert.Equal("Content", n.Event.Message));
    }

    [Fact]
    public async Task FailedSaveNeverPublishes()
    {
        _unitOfWork.Save = () => throw new InvalidOperationException("Simulated database failure");
        await Assert.ThrowsAsync<InvalidOperationException>(() => Handler().HandleAsync(new("Title", "Content")));
        Assert.Empty(_notifier.Sent);
    }

    [Fact]
    public async Task FailedRealtimeDoesNotFailCommittedCreateOrBlockOtherRecipients()
    {
        _notifier.FailRecipient = "recipient-a";
        var result = await Handler().HandleAsync(new("Title", "Content"));
        Assert.True(result.IsSuccess);
        Assert.Equal(1, _unitOfWork.Saves);
        Assert.Equal(2, _repository.Items.Count);
        Assert.Equal("recipient-b", Assert.Single(_notifier.Sent).User);
    }

    [Fact]
    public async Task NoRecipientsDoesNotSaveOrSend()
    {
        _repository.Recipients = [];
        var error = await Assert.ThrowsAsync<AppException>(() => Handler().HandleAsync(new("Title", "Content")));
        Assert.Same(ErrorCode.NotificationRecipientsNotFound, error.ErrorCode);
        Assert.Equal(0, _unitOfWork.Saves);
        Assert.Empty(_notifier.Sent);
    }

    [Theory]
    [InlineData(false, "ADMIN")]
    [InlineData(true, "JOBSEEKER")]
    public async Task HandlerAlsoEnforcesAdministratorIdentity(bool authenticated, string role)
    {
        _user.IsAuthenticated = authenticated;
        _user.Role = role;
        await Assert.ThrowsAsync<AppException>(() => Handler().HandleAsync(new("Title", "Content")));
        Assert.Empty(_repository.Items);
    }

    [Theory]
    [InlineData("ab", "Content", "SYSTEM", "ALL", 9003)]
    [InlineData(null, "Content", "SYSTEM", "ALL", 9003)]
    [InlineData("Title", "abcd", "SYSTEM", "ALL", 9004)]
    [InlineData("Title", null, "SYSTEM", "ALL", 9004)]
    [InlineData("Title", "Content", "SYSTEM", "UNKNOWN", 9002)]
    public async Task InvalidBroadcastUsesStandardErrorCodes(string? title, string? content, string? type, string role, int code)
    {
        var error = await Assert.ThrowsAsync<AppException>(() => Handler().HandleAsync(new(title, content, type, role)));
        Assert.Equal(code, error.ErrorCode.Code);
        Assert.Empty(_repository.Items);
    }

    [Theory]
    [InlineData(256, 5, 1, 9003)]
    [InlineData(3, 5001, 1, 9004)]
    [InlineData(3, 5, 51, 9005)]
    public async Task RejectsValuesBeyondDatabaseLimits(int title, int content, int type, int code)
    {
        var error = await Assert.ThrowsAsync<AppException>(() => Handler().HandleAsync(new(new('x', title), new('x', content), new('x', type))));
        Assert.Equal(code, error.ErrorCode.Code);
    }

    private sealed class Identity : ICurrentUser
    {
        public string? UserId => "admin";
        public string? Email => "admin@example.test";
        public string? Role { get; set; } = "ADMIN";
        public bool IsAuthenticated { get; set; } = true;
    }
    private sealed class Clock : IClock { public DateTime UtcNow => Now; }
    private sealed class Repository : INotificationBroadcastRepository
    {
        public IReadOnlyList<string> Recipients = ["recipient-a", "recipient-b"];
        public List<Notification> Items = [];
        public string? Role;
        public string? Excluded;
        public Task<IReadOnlyList<string>> GetRecipientIdsAsync(string targetRole, string excludedUserId, CancellationToken cancellationToken = default)
        { Role = targetRole; Excluded = excludedUserId; return Task.FromResult(Recipients); }
        public Task AddNotificationsAsync(IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken = default)
        { Items.AddRange(notifications); return Task.CompletedTask; }
    }
    private sealed class UnitOfWork : IUnitOfWork
    {
        public int Saves;
        public Action? Save;
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) { Save?.Invoke(); Saves++; return Task.FromResult(1); }
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
    private sealed class Notifier : IRealtimeNotifier
    {
        public List<(string User, RealtimeNotificationEvent Event)> Sent = [];
        public Action? BeforeSend;
        public string? FailRecipient;
        public Task SendNotificationToUserAsync(string userId, RealtimeNotificationEvent notification, CancellationToken cancellationToken = default)
        {
            BeforeSend?.Invoke();
            if (userId == FailRecipient) throw new InvalidOperationException("Simulated transport failure");
            Sent.Add((userId, notification)); return Task.CompletedTask;
        }
    }
}
