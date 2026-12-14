using System.Text.Json;
using CampusJob.API.Controllers;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Application.Features.Notifications.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Integration.Tests;

public class ModerationNotificationMySqlTests(ApplicationMySqlTestDatabase database) : IClassFixture<ApplicationMySqlTestDatabase>
{
    [ApplicationMySqlFact]
    public async Task PendingAndUpdatedNoticesAgreeWithRealtimeAndOpenTheExactNonDraftJob()
    {
        var job = await database.SeedAsync();
        await database.SeedAsync();
        await using var db = database.Context();
        var manager = new User
        {
            Id = "mgr_" + Guid.NewGuid().ToString("N"), Username = "moderator", Email = "manager@example.test",
            Role = await db.Roles.SingleAsync(r => r.Name == "MANAGER"), AccountStatus = AccountStatus.Active
        };
        db.Users.Add(manager);
        var entity = await db.Jobs.SingleAsync(j => j.Id == job.JobId);
        entity.ManagerModerationStatus = JobManagerModerationStatus.Pending;
        entity.AiModerationStatus = JobAiModerationStatus.Flagged;
        await db.SaveChangesAsync();
        var sender = new Sender();
        await using var services = new ServiceCollection().AddScoped(_ => database.Context())
            .AddSingleton<IRealtimeNotifier>(sender).BuildServiceProvider();
        var service = new ModerationNotificationService(services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<ModerationNotificationService>.Instance);
        await service.NotifyManagersPendingJobAsync(entity.Id, entity.Title);
        await service.NotifyManagersPendingJobAsync(entity.Id, entity.Title);
        await service.NotifyManagersJobUpdatedByRecruiterAsync(entity.Id, entity.Title,
            entity.AiModerationStatus, entity.ManagerModerationStatus, JobManagerModerationStatus.ChangesRequested);
        var notices = await db.Notifications.Where(n => n.UserId == manager.Id).ToListAsync();
        Assert.Equal(2, notices.Count);
        Assert.Equal(2, sender.Events.Count);
        foreach (var notice in notices)
        {
            var evt = Assert.Single(sender.Events, e => e.Id == notice.Id);
            var payload = JsonSerializer.Deserialize<JsonElement>(notice.Payload!);
            var realtime = JsonSerializer.SerializeToElement(evt.Payload);
            Assert.Equal(entity.Id, payload.GetProperty("jobId").GetInt64());
            Assert.Equal($"/manager/jobs?jobId={entity.Id}", payload.GetProperty("targetUrl").GetString());
            foreach (var field in payload.EnumerateObject())
                Assert.Equal(field.Value.ToString(), realtime.GetProperty(field.Name).ToString());
        }
        var controller = new ModerationController(null!, null!, null!, null!, db);
        async Task<JsonElement> GetItems()
        {
            var result = Assert.IsType<OkObjectResult>(await controller.GetJobs(null, null, 1, jobId: entity.Id));
            return JsonSerializer.SerializeToElement(result.Value).GetProperty("items");
        }
        Assert.Equal(entity.Id, Assert.Single((await GetItems()).EnumerateArray()).GetProperty("Id").GetInt64());
        entity.Status = JobStatus.Draft;
        await db.SaveChangesAsync();
        Assert.Empty((await GetItems()).EnumerateArray());
    }

    private sealed class Sender : IRealtimeNotifier
    {
        public List<RealtimeNotificationEvent> Events { get; } = [];
        public Task SendNotificationToUserAsync(string userId, RealtimeNotificationEvent notification, CancellationToken cancellationToken = default)
        {
            Events.Add(notification);
            return Task.CompletedTask;
        }
    }
}
