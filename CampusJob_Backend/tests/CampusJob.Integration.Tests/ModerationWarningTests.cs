using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Application.Features.Notifications.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Events;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Integration.Tests;

public sealed class ModerationWarningTests
{
    private static readonly DateTime Now = new(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task HiddenPostWarnsAuthorOnceAndJobSharesCounter()
    {
        var realtime = new Notifications();
        using var services = new ServiceCollection().AddLogging()
            .AddSingleton<IRealtimeNotifier>(realtime).BuildServiceProvider();
        await using var db = new CampusJobDbContext(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var unit = new EfUnitOfWork(db, services.GetRequiredService<IServiceScopeFactory>());
        db.Users.Add(new User { Id = "author", AccountStatus = AccountStatus.Active });
        var post = new Post { UserId = "author", Content = "Test" };
        var analysis = new AiModerationResult(AiAnalysisStatus.Success, [new("SPAM", 98, "Test")], "Vi phạm.");
        var rules = analysis.MatchRules([
            new ModerationRule { Id = 7, ModerationAction = ModerationRuleModerationAction.Flag },
            new ModerationRule { Id = 8, ModerationAction = ModerationRuleModerationAction.Flag },
            new ModerationRule { Id = 9, ModerationAction = ModerationRuleModerationAction.Hide }
        ]);
        var decision = new PostModerationDecision(PostModerationStatus.Hidden, 98, "{}", [7, 8, 9],
            Warning: analysis.GetAccountWarning(rules));
        decision.ApplyTo(post);
        db.Posts.Add(post);
        await unit.SaveChangesAsync();
        Assert.True(post.IsHidden);
        var notice = await db.Notifications.AsNoTracking().SingleAsync();
        Assert.Equal("author", notice.UserId);
        Assert.Equal(AiModerationWarning.PostKey(post.Id), notice.SourceEventKey);
        Assert.Contains("1/5", notice.Title);
        Assert.Contains("Vi phạm.", notice.Content);
        Assert.False(notice.IsRead);
        using var payload = JsonDocument.Parse(notice.Payload!);
        Assert.Equal(2, payload.RootElement.GetProperty("ruleIds").GetArrayLength());
        Assert.Equal(post.Id, payload.RootElement.GetProperty("postId").GetInt64());
        Assert.Equal("author", Assert.Single(realtime.Recipients));

        post.Content = "Reviewed again";
        decision.ApplyTo(post);
        await unit.SaveChangesAsync();
        Assert.Single(realtime.Recipients);

        var job = new Job { RecruiterId = "author", Title = "Test job", Salary = 30000m, Location = Recruiter.CreateDefaultLocation() };
        job.AddDomainEvent(decision.Warning!);
        db.Jobs.Add(job);
        await unit.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var author = await db.Users.SingleAsync();
        Assert.Equal(2, author.WarningCount);
        Assert.Equal(decision.Warning!.OccurredOnUtc.AddDays(3), author.NextWarningDecayAtUtc);
        Assert.Equal(2, await db.Notifications.CountAsync());
        Assert.Equal(2, realtime.Recipients.Count);
        Assert.True(await new JobModerationDecisionRepository(db).HasAiWarningAsync(job.Id));
    }

    [Fact]
    public async Task WorkerReducesOnlyDueAccountsAndDoesNotDoubleCount()
    {
        var name = Guid.NewGuid().ToString();
        await using var services = new ServiceCollection().AddDbContext<CampusJobDbContext>(
            options => options.UseInMemoryDatabase(name)).BuildServiceProvider();
        var scopes = services.GetRequiredService<IServiceScopeFactory>();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        db.Users.AddRange(
            new() { Id = "due", WarningCount = 2, NextWarningDecayAtUtc = Now },
            new() { Id = "later", WarningCount = 2, NextWarningDecayAtUtc = Now.AddSeconds(1) },
            new() { Id = "overdue", WarningCount = 2, NextWarningDecayAtUtc = Now.AddDays(-4) });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var worker = new AIModerationWorker(NullLogger<AIModerationWorker>.Instance, scopes, new Clock());
        await worker.ApplyDueWarningsAsync(default);
        await worker.ApplyDueWarningsAsync(default);
        var users = await db.Users.ToDictionaryAsync(u => u.Id);
        Assert.Equal(1, users["due"].WarningCount);
        Assert.Equal(Now.AddDays(3), users["due"].NextWarningDecayAtUtc);
        Assert.Equal(2, users["later"].WarningCount);
        Assert.Equal(0, users["overdue"].WarningCount);
        Assert.Null(users["overdue"].NextWarningDecayAtUtc);
    }

    [ApplicationMySqlFact]
    public async Task MigrationPreservesExistingWarningsAndRollbackDoesNotPublish()
    {
        var fixture = new ApplicationMySqlTestDatabase();
        await fixture.InitializeAsync();
        try
        {
            var scenario = await fixture.SeedAsync();
            await using var db = fixture.Context();
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261207072813_AddGeneralCriterionPassThreshold");
            await db.Database.ExecuteSqlRawAsync("UPDATE recruiter SET job_rejection_warning_count = 3");
            var lastWarning = DateTime.UtcNow.Date.AddDays(-1);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO notification (user_id, notification_type, source_event_type, title, content, created_at)
                SELECT id, 'JOB_MODERATION', 'JOB_MOD_REJECTED', 'Cảnh cáo lần 3/5', 'Test', {lastWarning}
                FROM recruiter
                """);
            await migrator.MigrateAsync();
            var job = await db.Jobs.SingleAsync(j => j.Id == scenario.JobId);
            var recruiter = await db.Users.SingleAsync(u => u.Id == job.RecruiterId);
            Assert.Equal(3, recruiter.WarningCount);
            Assert.Equal(lastWarning.AddDays(3), recruiter.NextWarningDecayAtUtc);
            var seeker = await db.Users.SingleAsync(u => u.Id == scenario.Owner);
            Assert.Equal(0, seeker.WarningCount);
            Assert.Null(seeker.NextWarningDecayAtUtc);

            var realtime = new Notifications();
            using var services = new ServiceCollection().AddLogging()
                .AddSingleton<IRealtimeNotifier>(realtime).BuildServiceProvider();
            var unit = new EfUnitOfWork(db, services.GetRequiredService<IServiceScopeFactory>());
            await unit.BeginTransactionAsync();
            job.IsHidden = true;
            job.AddDomainEvent(new AiModerationWarning("Test", [1], DateTime.UtcNow));
            await unit.SaveChangesAsync();
            Assert.Equal(4, recruiter.WarningCount);
            await unit.RollbackTransactionAsync();
            db.ChangeTracker.Clear();
            Assert.Equal(3, (await db.Users.SingleAsync(u => u.Id == job.RecruiterId)).WarningCount);
            Assert.False(await db.Notifications.AnyAsync(n => n.SourceEventType == "AI_MODERATION_WARNING"));
            Assert.Empty(realtime.Recipients);

            var post = new Post { UserId = scenario.Owner, Content = "Test", Type = PostType.Tip };
            post.AddDomainEvent(new AiModerationWarning("Test", [1], DateTime.UtcNow));
            db.Posts.Add(post);
            await unit.SaveChangesAsync();
            db.ChangeTracker.Clear();
            Assert.Equal(1, (await db.Users.SingleAsync(u => u.Id == scenario.Owner)).WarningCount);
            Assert.Equal(AiModerationWarning.PostKey(post.Id),
                (await db.Notifications.SingleAsync(n => n.UserId == scenario.Owner)).SourceEventKey);
            Assert.Equal(scenario.Owner, Assert.Single(realtime.Recipients));

            var reviewedJob = await db.Jobs.SingleAsync(j => j.Id == scenario.JobId);
            reviewedJob.IsHidden = true;
            reviewedJob.AddDomainEvent(new AiModerationWarning("Test", [1], DateTime.UtcNow));
            await unit.BeginTransactionAsync();
            await unit.SaveChangesAsync();
            Assert.Single(realtime.Recipients);
            await unit.CommitTransactionAsync();
            Assert.Equal(job.RecruiterId, realtime.Recipients.Last());
            Assert.Equal(2, realtime.Recipients.Count);
            Assert.Equal(4, (await db.Users.AsNoTracking().SingleAsync(u => u.Id == job.RecruiterId)).WarningCount);
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }

    private sealed class Clock : IClock { public DateTime UtcNow => Now; }

    private sealed class Notifications : IRealtimeNotifier
    {
        public List<string> Recipients { get; } = [];
        public Task SendNotificationToUserAsync(string userId, RealtimeNotificationEvent notification, CancellationToken cancellationToken = default)
        {
            Recipients.Add(userId);
            return Task.CompletedTask;
        }
    }
}
