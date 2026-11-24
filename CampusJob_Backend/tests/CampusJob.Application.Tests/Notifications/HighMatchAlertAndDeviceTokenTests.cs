using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Notifications;
using CampusJob.Application.Features.Notifications.Commands.DeviceTokens;
using CampusJob.Application.Features.Preferences;
using CampusJob.Application.Features.Preferences.Commands.UpdatePreferences;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests.Notifications;

public class HighMatchAlertAndDeviceTokenTests
{
    [Theory]
    [InlineData(50)]
    [InlineData(80)]
    [InlineData(95)]
    public void ValidateUpdatePreferences_AcceptsValidAlertThresholds(int threshold)
    {
        var command = new UpdateJobSeekerPreferencesCommand
        {
            MaxDistanceKm = 10,
            WeightDistance = 1,
            WeightSalary = 1,
            WeightCategory = 1,
            WeightSchedule = 1,
            HighMatchAlertEnabled = true,
            HighMatchAlertThreshold = threshold
        };

        var ex = Record.Exception(() => JobSeekerPreferenceRules.ValidateUpdatePreferences(command));
        Assert.Null(ex);
    }

    [Theory]
    [InlineData(49)]
    [InlineData(96)]
    [InlineData(0)]
    public void ValidateUpdatePreferences_RejectsOutOfRangeAlertThresholds(int threshold)
    {
        var command = new UpdateJobSeekerPreferencesCommand
        {
            MaxDistanceKm = 10,
            WeightDistance = 1,
            WeightSalary = 1,
            WeightCategory = 1,
            WeightSchedule = 1,
            HighMatchAlertEnabled = true,
            HighMatchAlertThreshold = threshold
        };

        var ex = Assert.Throws<ValidationException>(() => JobSeekerPreferenceRules.ValidateUpdatePreferences(command));
        Assert.True(ex.Errors.ContainsKey(nameof(UpdateJobSeekerPreferencesCommand.HighMatchAlertThreshold)));
    }

    [Fact]
    public void NotificationOutboxEvent_Bind_CopiesPayloadToNotification()
    {
        var payload = JsonSerializer.Serialize(new
        {
            alertMode = HighMatchAlertConstants.AlertModeDigest,
            jobIds = new[] { 101L, 102L },
            minScore = 80,
            targetUrl = "#/jobs?tab=matching&minScore=80&alertJobs=101,102"
        });
        var notification = new Notification
        {
            UserId = "js-1",
            NotificationType = HighMatchAlertConstants.NotificationType,
            Title = "Có 2 việc làm mới phù hợp > 80%",
            Content = "Nổi bật: Pha chế (91%), Gia sư (86%)"
        };
        var outbox = new NotificationOutbox
        {
            EventKey = "high-match:js-1:test",
            EventType = HighMatchAlertConstants.EventType,
            RecipientUserId = "js-1",
            Payload = payload,
            DeliveryStatus = NotificationOutboxDeliveryStatus.Pending
        };

        NotificationOutboxEvent.Bind(notification, outbox);

        Assert.Equal(payload, notification.Payload);
        Assert.Equal(outbox.EventKey, notification.SourceEventKey);
    }

    [Fact]
    public async Task RegisterAndUnregisterDeviceToken_ValidatesAndPersists()
    {
        var repo = new InMemoryDeviceTokenRepository();
        var uow = new StubUnitOfWork();
        var clock = new FixedClock(new DateTime(2026, 11, 23, 8, 0, 0, DateTimeKind.Utc));
        var user = new AuthenticatedUser("user-42");

        var registerHandler = new RegisterDeviceTokenHandler(user, repo, uow, clock);
        var result = await registerHandler.HandleAsync(new RegisterDeviceTokenCommand("fcm-token-abc", "android", "dev-1"));

        Assert.True(result.IsSuccess);
        Assert.Single(repo.Tokens);
        Assert.True(repo.Tokens[0].IsActive);
        Assert.Equal("user-42", repo.Tokens[0].UserId);

        var unregisterHandler = new UnregisterDeviceTokenHandler(user, repo, uow);
        await unregisterHandler.HandleAsync(new UnregisterDeviceTokenCommand("fcm-token-abc"));

        Assert.False(repo.Tokens[0].IsActive);
    }

    [Fact]
    public async Task RegisterDeviceToken_RejectsInvalidPlatform()
    {
        var repo = new InMemoryDeviceTokenRepository();
        var uow = new StubUnitOfWork();
        var clock = new FixedClock(DateTime.UtcNow);
        var user = new AuthenticatedUser("user-42");

        var handler = new RegisterDeviceTokenHandler(user, repo, uow, clock);
        await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(new RegisterDeviceTokenCommand("fcm-token-abc", "blackberry")));
    }

    private sealed class AuthenticatedUser(string userId) : ICurrentUser
    {
        public string? UserId => userId;
        public string? Email => "student@campusjob.vn";
        public string? Role => "JobSeeker";
        public bool IsAuthenticated => true;
    }

    private sealed class FixedClock(DateTime utcNow) : IClock
    {
        public DateTime UtcNow => utcNow;
    }

    private sealed class StubUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task BeginReadCommittedTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class InMemoryDeviceTokenRepository : IUserDeviceTokenRepository
    {
        public List<UserDeviceToken> Tokens { get; } = [];

        public Task UpsertAsync(string userId, string deviceToken, string platform, string? deviceId, DateTime nowUtc, CancellationToken cancellationToken = default)
        {
            var existing = Tokens.FirstOrDefault(t => t.DeviceToken == deviceToken);
            if (existing is not null)
            {
                existing.UserId = userId;
                existing.Platform = platform;
                existing.IsActive = true;
                existing.LastSeenAtUtc = nowUtc;
            }
            else
            {
                Tokens.Add(new UserDeviceToken
                {
                    UserId = userId,
                    DeviceToken = deviceToken,
                    Platform = platform,
                    DeviceId = deviceId,
                    IsActive = true,
                    LastSeenAtUtc = nowUtc,
                    CreatedAtUtc = nowUtc
                });
            }
            return Task.CompletedTask;
        }

        public Task DeactivateAsync(string userId, string deviceToken, CancellationToken cancellationToken = default)
        {
            var existing = Tokens.FirstOrDefault(t => t.DeviceToken == deviceToken && t.UserId == userId);
            if (existing is not null) existing.IsActive = false;
            return Task.CompletedTask;
        }

        public Task DeactivateTokensAsync(IEnumerable<string> deviceTokens, CancellationToken cancellationToken = default)
        {
            var set = deviceTokens.ToHashSet();
            foreach (var t in Tokens.Where(x => set.Contains(x.DeviceToken))) t.IsActive = false;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<UserDeviceToken>> GetActiveByUserIdAsync(string userId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<UserDeviceToken>>(Tokens.Where(t => t.UserId == userId && t.IsActive).ToList());
    }
}
