using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Notifications.Commands.BroadcastNotification;
using CampusJob.Application.Features.Notifications;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Tests;

public sealed class NotificationBroadcastHandlerTests
{
    private readonly Repository _repository = new();
    private readonly UnitOfWork _unitOfWork = new();
    private readonly Outbox _outbox = new();
    private readonly Identity _user = new();
    private static readonly DateTime Now = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);
    private BroadcastNotificationHandler Handler() => new(_repository, _outbox, _unitOfWork, _user, new Clock());

    [Fact]
    public async Task QueuesTheWholeAudienceBeforeOneSaveWithoutSendingInTheRequest()
    {
        _unitOfWork.Save = () => Assert.Equal(2, _outbox.Items.Count);
        var result = await Handler().HandleAsync(new(" Announcement ", " Content ", " system ", " recruiter "));
        Assert.True(result.IsSuccess);
        Assert.Equal("RECRUITER", _repository.Role);
        Assert.Equal("admin", _repository.Excluded);
        Assert.Equal(2, result.Value.TotalSent);
        Assert.Equal("Announcement", result.Value.Title);
        Assert.Equal(Now, result.Value.CreatedAtUtc);
        Assert.Equal(new[] { "recipient-a", "recipient-b" }, _outbox.Items.Select(n => n.RecipientUserId));
        Assert.All(_outbox.Items, n => Assert.Equal("Content", n.Content));
        Assert.Equal(1, _unitOfWork.Saves);
    }

    [Fact]
    public async Task FailedSaveNeverPublishes()
    {
        _unitOfWork.Save = () => throw new InvalidOperationException("Simulated database failure");
        await Assert.ThrowsAsync<InvalidOperationException>(() => Handler().HandleAsync(new("Title", "Content")));
        Assert.Equal(0, _unitOfWork.Saves);
    }

    [Fact]
    public async Task EachRecipientHasAStableUniqueEventKeyInTheSameBroadcast()
    {
        var result = await Handler().HandleAsync(new("Title", "Content"));
        Assert.True(result.IsSuccess);
        Assert.Equal(1, _unitOfWork.Saves);
        Assert.Equal(2, _outbox.Items.Count);
        Assert.Equal(2, _outbox.Items.Select(n => n.EventKey).Distinct().Count());
        Assert.Single(_outbox.Items.Select(n => n.EventKey.Split(':')[1]).Distinct());
        Assert.All(_outbox.Items, row => Assert.Equal("SYSTEM_ANNOUNCEMENT", row.EventType));
    }

    [Fact]
    public async Task NoRecipientsDoesNotSaveOrSend()
    {
        _repository.Recipients = [];
        var error = await Assert.ThrowsAsync<AppException>(() => Handler().HandleAsync(new("Title", "Content")));
        Assert.Same(ErrorCode.NotificationRecipientsNotFound, error.ErrorCode);
        Assert.Equal(0, _unitOfWork.Saves);
        Assert.Empty(_outbox.Items);
    }

    [Theory]
    [InlineData(false, "ADMIN")]
    [InlineData(true, "JOBSEEKER")]
    public async Task HandlerAlsoEnforcesAdministratorIdentity(bool authenticated, string role)
    {
        _user.IsAuthenticated = authenticated;
        _user.Role = role;
        await Assert.ThrowsAsync<AppException>(() => Handler().HandleAsync(new("Title", "Content")));
        Assert.Empty(_outbox.Items);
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
        Assert.Empty(_outbox.Items);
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
        public string? Role;
        public string? Excluded;
        public Task<IReadOnlyList<string>> GetRecipientIdsAsync(string targetRole, string excludedUserId, CancellationToken cancellationToken = default)
        { Role = targetRole; Excluded = excludedUserId; return Task.FromResult(Recipients); }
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
    private sealed class Outbox : INotificationOutboxRepository
    {
        public List<NotificationOutbox> Items = [];
        public Task<bool> AddAsync(Notification notification, NotificationOutbox outbox, CancellationToken cancellationToken = default)
        {
            NotificationOutboxEvent.Bind(notification, outbox);
            Items.Add(outbox); return Task.FromResult(true);
        }
        public Task<IReadOnlyList<long>> GetDispatchCandidateIdsAsync(DateTime nowUtc, int batchSize, long afterId = 0, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<NotificationOutbox?> GetForUpdateAsync(long id, bool skipLocked, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Notification?> GetNotificationForDispatchAsync(long id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
