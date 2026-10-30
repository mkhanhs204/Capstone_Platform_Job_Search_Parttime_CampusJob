using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Notifications.Commands.MarkAllNotificationsAsRead;
using CampusJob.Application.Features.Notifications.Commands.MarkNotificationAsRead;
using CampusJob.Application.Features.Notifications.Queries.GetNotifications;
using CampusJob.Application.Features.Notifications.Queries.GetUnreadNotificationCount;
using CampusJob.Domain.Entities;
using Xunit;

namespace CampusJob.Application.Tests;

public class NotificationHandlerTests
{
    private class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "user_123";
        public string? Email { get; set; } = "user@example.com";
        public string? Role { get; set; } = "JOBSEEKER";
        public bool IsAuthenticated { get; set; } = true;
    }

    private class FakeNotificationRepository : INotificationRepository
    {
        public readonly List<Notification> Notifications = new();

        public Task<(IReadOnlyCollection<Notification> Items, int TotalCount)> GetUserNotificationsPagedAsync(
            string userId,
            bool? isRead,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            var query = Notifications.Where(n => n.UserId == userId);
            if (isRead.HasValue)
            {
                query = query.Where(n => n.IsRead == isRead.Value);
            }

            var totalCount = query.Count();
            var items = query
                .OrderByDescending(n => n.CreatedAtUtc)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            return Task.FromResult<(IReadOnlyCollection<Notification>, int)>((items, totalCount));
        }

        public Task<int> GetUnreadCountAsync(string userId, CancellationToken cancellationToken = default)
        {
            var count = Notifications.Count(n => n.UserId == userId && !n.IsRead);
            return Task.FromResult(count);
        }

        public Task<Notification?> GetByIdAndUserIdAsync(long id, string userId, CancellationToken cancellationToken = default)
        {
            var item = Notifications.FirstOrDefault(n => n.Id == id && n.UserId == userId);
            return Task.FromResult(item);
        }

        public Task<bool> MarkAsReadAsync(long id, string userId, CancellationToken cancellationToken = default)
        {
            var item = Notifications.FirstOrDefault(n => n.Id == id && n.UserId == userId);
            if (item == null) return Task.FromResult(false);

            item.MarkAsRead();
            return Task.FromResult(true);
        }

        public Task<int> MarkAllAsReadAsync(string userId, CancellationToken cancellationToken = default)
        {
            var unread = Notifications.Where(n => n.UserId == userId && !n.IsRead).ToList();
            foreach (var n in unread)
            {
                n.MarkAsRead();
            }
            return Task.FromResult(unread.Count);
        }

        public Task<bool> DeleteAsync(long id, string userId, CancellationToken cancellationToken = default)
        {
            var item = Notifications.FirstOrDefault(n => n.Id == id && n.UserId == userId);
            if (item == null) return Task.FromResult(false);

            Notifications.Remove(item);
            return Task.FromResult(true);
        }
    }

    [Fact]
    public async Task GetNotifications_WhenUnauthenticated_ThrowsException()
    {
        var fakeUser = new FakeCurrentUser { UserId = null, IsAuthenticated = false };
        var repo = new FakeNotificationRepository();
        var handler = new GetNotificationsHandler(repo, fakeUser);

        await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetNotificationsQuery()));
    }

    [Fact]
    public async Task GetNotifications_ReturnsUserNotificationsOnly()
    {
        var fakeUser = new FakeCurrentUser { UserId = "user_1" };
        var repo = new FakeNotificationRepository();
        repo.Notifications.AddRange(new[]
        {
            new Notification { Id = 1, UserId = "user_1", Title = "Title 1", Content = "Content 1", IsRead = false, CreatedAtUtc = DateTime.UtcNow },
            new Notification { Id = 2, UserId = "user_1", Title = "Title 2", Content = "Content 2", IsRead = true, CreatedAtUtc = DateTime.UtcNow },
            new Notification { Id = 3, UserId = "user_2", Title = "Title 3", Content = "Content 3", IsRead = false, CreatedAtUtc = DateTime.UtcNow }
        });

        var handler = new GetNotificationsHandler(repo, fakeUser);
        var result = await handler.HandleAsync(new GetNotificationsQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.TotalCount);
        Assert.All(result.Value.Items, item => Assert.True(item.Id == 1 || item.Id == 2));
    }

    [Fact]
    public async Task GetNotifications_FilterByUnread_ReturnsOnlyUnread()
    {
        var fakeUser = new FakeCurrentUser { UserId = "user_1" };
        var repo = new FakeNotificationRepository();
        repo.Notifications.AddRange(new[]
        {
            new Notification { Id = 1, UserId = "user_1", Title = "T1", Content = "C1", IsRead = false },
            new Notification { Id = 2, UserId = "user_1", Title = "T2", Content = "C2", IsRead = true }
        });

        var handler = new GetNotificationsHandler(repo, fakeUser);
        var result = await handler.HandleAsync(new GetNotificationsQuery(IsRead: false));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.TotalCount);
        Assert.False(result.Value.Items.First().IsRead);
    }

    [Fact]
    public async Task GetUnreadCount_ReturnsCorrectCount()
    {
        var fakeUser = new FakeCurrentUser { UserId = "user_1" };
        var repo = new FakeNotificationRepository();
        repo.Notifications.AddRange(new[]
        {
            new Notification { Id = 1, UserId = "user_1", Title = "T1", Content = "C1", IsRead = false },
            new Notification { Id = 2, UserId = "user_1", Title = "T2", Content = "C2", IsRead = false },
            new Notification { Id = 3, UserId = "user_1", Title = "T3", Content = "C3", IsRead = true },
            new Notification { Id = 4, UserId = "user_other", Title = "T4", Content = "C4", IsRead = false }
        });

        var handler = new GetUnreadNotificationCountHandler(repo, fakeUser);
        var result = await handler.HandleAsync(new GetUnreadNotificationCountQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.UnreadCount);
    }

    [Fact]
    public async Task MarkAsRead_WhenNotificationExists_MarksAsRead()
    {
        var fakeUser = new FakeCurrentUser { UserId = "user_1" };
        var repo = new FakeNotificationRepository();
        repo.Notifications.Add(new Notification { Id = 10, UserId = "user_1", Title = "T", Content = "C", IsRead = false });

        var handler = new MarkNotificationAsReadHandler(repo, fakeUser);
        var result = await handler.HandleAsync(new MarkNotificationAsReadCommand(10));

        Assert.True(result.IsSuccess);
        Assert.True(repo.Notifications.First(n => n.Id == 10).IsRead);
    }

    [Fact]
    public async Task MarkAsRead_WhenNotificationBelongsToAnotherUser_ThrowsNotFound()
    {
        var fakeUser = new FakeCurrentUser { UserId = "user_1" };
        var repo = new FakeNotificationRepository();
        repo.Notifications.Add(new Notification { Id = 20, UserId = "user_2", Title = "T", Content = "C", IsRead = false });

        var handler = new MarkNotificationAsReadHandler(repo, fakeUser);
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new MarkNotificationAsReadCommand(20)));

        Assert.Equal(ErrorCode.NotificationNotFound.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task MarkAllAsRead_MarksAllUserNotificationsAsRead()
    {
        var fakeUser = new FakeCurrentUser { UserId = "user_1" };
        var repo = new FakeNotificationRepository();
        repo.Notifications.AddRange(new[]
        {
            new Notification { Id = 1, UserId = "user_1", Title = "T1", Content = "C1", IsRead = false },
            new Notification { Id = 2, UserId = "user_1", Title = "T2", Content = "C2", IsRead = false },
            new Notification { Id = 3, UserId = "user_other", Title = "T3", Content = "C3", IsRead = false }
        });

        var handler = new MarkAllNotificationsAsReadHandler(repo, fakeUser);
        var result = await handler.HandleAsync(new MarkAllNotificationsAsReadCommand());

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value);
        Assert.True(repo.Notifications.First(n => n.Id == 1).IsRead);
        Assert.True(repo.Notifications.First(n => n.Id == 2).IsRead);
        Assert.False(repo.Notifications.First(n => n.Id == 3).IsRead); // untouched
    }
}
