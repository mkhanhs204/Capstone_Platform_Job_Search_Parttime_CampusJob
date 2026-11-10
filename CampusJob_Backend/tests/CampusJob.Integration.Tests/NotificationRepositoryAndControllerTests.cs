using System.Reflection;
using CampusJob.API.Controllers;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Notifications.Commands.MarkAllNotificationsAsRead;
using CampusJob.Application.Features.Notifications.Commands.MarkNotificationAsRead;
using CampusJob.Application.Features.Notifications.DTOs;
using CampusJob.Application.Features.Notifications.Queries.GetNotifications;
using CampusJob.Application.Features.Notifications.Queries.GetUnreadNotificationCount;
using CampusJob.Domain.Entities;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CampusJob.Integration.Tests;

public sealed class NotificationRepositoryAndControllerTests
{
    private sealed class TestDbContext(DbContextOptions<CampusJobDbContext> options) : CampusJobDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Job>().Ignore(row => row.Location);
            modelBuilder.Entity<Recruiter>().Ignore(row => row.Location);
            modelBuilder.Entity<JobSeeker>().Ignore(row => row.Location);
        }
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; } = "user-1";
        public string? Email { get; set; } = "user1@campusjob.vn";
        public string? Role { get; set; } = "JOBSEEKER";
        public bool IsAuthenticated { get; set; } = true;
    }

    private static DbContextOptions<CampusJobDbContext> CreateInMemoryOptions()
        => new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

    [Fact]
    public async Task NotificationRepository_And_NotificationsController_WorkEndToEnd_AndEnforceAuthorize()
    {
        var authorizeAttr = typeof(NotificationsController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authorizeAttr);

        await using var context = new TestDbContext(CreateInMemoryOptions());
        var repo = new NotificationRepository(context);
        var currentUser = new FakeCurrentUser { UserId = "seeker-1", Role = "JOBSEEKER" };
        var now = DateTime.UtcNow;

        context.Notifications.AddRange(
            new Notification
            {
                Id = 1, UserId = "seeker-1", NotificationType = "APPLICATION_ACCEPTED",
                Title = "Thông báo 1", Content = "Nội dung 1", IsRead = false, CreatedAtUtc = now.AddMinutes(-10)
            },
            new Notification
            {
                Id = 2, UserId = "seeker-1", NotificationType = "JOB_OFFER_RECEIVED",
                Title = "Thông báo 2", Content = "Nội dung 2", IsRead = false, CreatedAtUtc = now.AddMinutes(-5)
            },
            new Notification
            {
                Id = 3, UserId = "seeker-2", NotificationType = "OTHER_USER",
                Title = "Thông báo người khác", Content = "Nội dung 3", IsRead = false, CreatedAtUtc = now
            });
        await context.SaveChangesAsync();

        var controller = new NotificationsController(
            new GetNotificationsHandler(repo, currentUser),
            new GetUnreadNotificationCountHandler(repo, currentUser),
            new MarkNotificationAsReadHandler(repo, currentUser),
            new MarkAllNotificationsAsReadHandler(repo, currentUser));

        var unreadActionResult = await controller.GetUnreadCount();
        var unreadOk = Assert.IsType<OkObjectResult>(unreadActionResult.Result);
        var unreadDto = Assert.IsType<UnreadNotificationCountDto>(unreadOk.Value);
        Assert.Equal(2, unreadDto.UnreadCount);

        var listActionResult = await controller.GetNotifications(isRead: false, pageNumber: 1, pageSize: 10);
        var listOk = Assert.IsType<OkObjectResult>(listActionResult.Result);
        var page = Assert.IsType<PaginatedResult<NotificationDto>>(listOk.Value);
        Assert.Equal(2, page.TotalCount);
        Assert.Equal(2, page.Items.First().Id);

        var markOneResult = await controller.MarkAsRead(1);
        Assert.IsType<OkObjectResult>(markOneResult);
        Assert.Equal(1, await repo.GetUnreadCountAsync("seeker-1"));

        var markAllResult = await controller.MarkAllAsRead();
        Assert.IsType<OkObjectResult>(markAllResult);
        Assert.Equal(0, await repo.GetUnreadCountAsync("seeker-1"));

        Assert.False(await repo.DeleteAsync(3, "seeker-1"));
        Assert.True(await repo.DeleteAsync(1, "seeker-1"));
    }
}
