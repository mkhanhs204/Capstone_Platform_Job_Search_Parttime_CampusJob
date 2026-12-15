using System.Net;
using System.Security.Claims;
using System.Text.Json;
using CampusJob.API.Middleware;
using CampusJob.API.Services;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Logging;
using CampusJob.Application.Features.SystemLog.DTOs;
using CampusJob.Application.Features.SystemLog.Query.GetSystemLogs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Logging;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Restore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusJob.Integration.Tests;

public sealed class SystemAuditTests
{
    [Fact]
    public async Task Writer_UsesAnotherContextAndDoesNotRecursivelyLogItsOwnInserts()
    {
        var options = Options();
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<ISystemAudit, SystemAudit>();
        services.AddScoped<CampusJobDbContext>(provider => new AuditTestContext(options, provider.GetRequiredService<ISystemAudit>()));
        await using var provider = services.BuildServiceProvider();
        using var request = provider.CreateScope();
        var database = request.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        database.Users.Add(User("pending"));
        await provider.GetRequiredService<ISystemAudit>().WriteAsync(AuditLog.Create("TEST_EVENT", "Kiểm tra ghi nhật ký."));
        using var check = provider.CreateScope();
        var checkDatabase = check.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        Assert.False(await checkDatabase.Users.AnyAsync());
        Assert.Single(await checkDatabase.SystemLogs.ToListAsync());
        await database.SaveChangesAsync();
        Assert.Equal(2, await checkDatabase.SystemLogs.CountAsync());
    }

    [Fact]
    public void SensitiveFields_AreRedactedRecursivelyAndExceptionMessagesAreNotCaptured()
    {
        Exception error;
        try { throw new InvalidOperationException("private-exception-message"); }
        catch (Exception exception) { error = exception; }
        var log = AuditLog.Create("TEST", "password=private-message-value", new
        {
            access_token = "private-access-token", nested = new { PasswordHash = "private-hash", otpCode = "123456" },
            payload = "private-body", keep = "visible"
        }, exception: error, metadata: new(Path: "/api/jobs?key=private-url-key", IpAddress: "203.0.113.10"));
        var serialized = JsonSerializer.Serialize(log);
        foreach (var secret in new[] { "private-exception-message", "private-message-value", "private-access-token", "private-hash", "123456", "private-body", "private-url-key" }) Assert.DoesNotContain(secret, serialized);
        Assert.Contains("visible", log.DetailsJson);
        Assert.Contains("stackTrace", log.DetailsJson);
        Assert.Contains(nameof(SystemAuditTests), log.DetailsJson);
        Assert.Equal("/api/jobs", log.RequestPath);
    }

    [Fact]
    public async Task RoleChange_IncludesOriginalNewValuesActorIpAndProvidedReason()
    {
        var options = Options();
        await using (var seed = new AuditTestContext(options))
        {
            seed.Roles.AddRange(new Role { Id = 1, Name = "JOBSEEKER" }, new Role { Id = 2, Name = "MANAGER" });
            seed.Users.Add(User("target")); await seed.SaveChangesAsync();
        }
        var audit = new RecordingAudit();
        using var scope = AuditLog.Begin(new("admin", "Quản trị viên", "203.0.113.10", Source: "API", Reason: "Phân công quản lý"));
        await using var db = new AuditTestContext(options, audit);
        var target = await db.Users.Include(row => row.Role).SingleAsync();
        target.RoleId = 2; target.Role = await db.Roles.SingleAsync(role => role.Id == 2);
        await db.SaveChangesAsync();
        var log = Assert.Single(audit.Logs);
        Assert.Equal("USER_ROLE_CHANGED", log.EventType); Assert.Equal("admin", log.ActorUserId);
        using var details = JsonDocument.Parse(log.DetailsJson!);
        var data = details.RootElement.GetProperty("data");
        Assert.Equal(1, data.GetProperty("before").GetProperty("RoleId").GetInt64());
        Assert.Equal(2, data.GetProperty("after").GetProperty("RoleId").GetInt64());
        Assert.Equal("target", data.GetProperty("targetId").GetString());
        Assert.Equal("Phân công quản lý", details.RootElement.GetProperty("reason").GetString());
        Assert.Equal("203.0.113.10", details.RootElement.GetProperty("ipAddress").GetString());
    }

    [Fact]
    public async Task FailedSave_DoesNotEmitSuccessAudits()
    {
        var audit = new RecordingAudit();
        var options = new DbContextOptionsBuilder<CampusJobDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).AddInterceptors(new FailSave()).Options;
        await using var db = new AuditTestContext(options, audit);
        db.Users.Add(User("failed"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        Assert.Empty(audit.Logs);
    }

    [Fact]
    public async Task ExplicitTransaction_EmitsOnlyAfterCommitAndDiscardsRolledBackAudits()
    {
        var audit = new RecordingAudit();
        var options = new DbContextOptionsBuilder<CampusJobDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ReplaceService<IDbContextTransactionManager, ControlledTransactions>().Options;
        await using var db = new AuditTestContext(options, audit);
        // InMemory cannot roll back records. This test controls transaction lifecycle to verify the audit buffer.
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            db.Users.Add(User("committed")); await db.SaveChangesAsync();
            Assert.Empty(audit.Logs);
            await transaction.CommitAsync();
            await db.CommitAuditsAsync(transaction.TransactionId);
        }
        Assert.Single(audit.Logs);
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            db.Users.Add(User("rolled-back")); await db.SaveChangesAsync();
            Assert.Single(audit.Logs);
            await transaction.RollbackAsync(); db.DiscardAudits(transaction.TransactionId);
            await db.CommitAuditsAsync(transaction.TransactionId);
        }
        Assert.Single(audit.Logs);
    }

    [Fact]
    public async Task Moderation_DoesNotDuplicateVisibilityEventAndPreservesDecisionReasonAndReportId()
    {
        var options = Options();
        await using (var seed = new AuditTestContext(options)) { seed.Posts.Add(new Post { Id = 10, UserId = "owner", Content = "private-content" }); await seed.SaveChangesAsync(); }
        var audit = new RecordingAudit();
        await using var db = new AuditTestContext(options, audit);
        (await db.Posts.SingleAsync()).IsHidden = true;
        db.ModerationActions.Add(new ModerationAction { ModeratorId = "manager", ReportId = 20, ContentType = ModerationActionContentType.Post, TargetId = "10", Action = ModerationActionAction.Hide, Reason = "Nội dung vi phạm", PreviousStatus = "Visible", NewStatus = "Hidden" });
        await db.SaveChangesAsync();
        var log = Assert.Single(audit.Logs);
        Assert.Equal("MODERATION_ACTION", log.EventType); Assert.Equal("manager", log.ActorUserId);
        using var json = JsonDocument.Parse(log.DetailsJson!);
        var after = json.RootElement.GetProperty("data").GetProperty("after");
        Assert.Equal(20, after.GetProperty("ReportId").GetInt64());
        Assert.Equal("Nội dung vi phạm", after.GetProperty("Reason").GetString());
        Assert.DoesNotContain("private-content", log.DetailsJson);
    }

    [Fact]
    public async Task OfferHistory_ProducesOneEventWithApplicationAndShiftIdentifiers()
    {
        var options = Options();
        await using (var seed = new AuditTestContext(options)) { seed.Applications.Add(new CampusJob.Domain.Entities.Application { Id = 5, JobSeekerId = "seeker", JobId = 8, JobTimeSlotId = 12 }); await seed.SaveChangesAsync(); }
        var audit = new RecordingAudit(); await using var db = new AuditTestContext(options, audit);
        var application = await db.Applications.SingleAsync(); application.ChangeStatus(ApplicationStatus.Offered);
        db.ApplicationStatusHistories.Add(new ApplicationStatusHistory { ApplicationId = 5, ActorUserId = "recruiter", OldStatus = "PENDING", NewStatus = "OFFERED", ReasonCode = "SEND_OFFER" });
        await db.SaveChangesAsync();
        var log = Assert.Single(audit.Logs); Assert.Equal("OFFER_SENT", log.EventType);
        using var json = JsonDocument.Parse(log.DetailsJson!);
        var data = json.RootElement.GetProperty("data");
        Assert.Equal(5, data.GetProperty("after").GetProperty("ApplicationId").GetInt64());
        Assert.Equal(12, data.GetProperty("context").GetProperty("shiftId").GetInt64());
    }

    [Theory]
    [InlineData(401, "LOGIN_FAILED")]
    [InlineData(403, "LOGIN_REJECTED")]
    public async Task FailedLogin_HasNoActorFromAnExistingSession(int status, string expected)
    {
        var context = HttpContext("Auth", "Login", anonymous: true); context.User = Principal("previous-user"); context.Response.StatusCode = status;
        var log = HttpAudit.Event(context)!;
        Assert.Equal(expected, log.EventType); Assert.Null(log.ActorUserId);
        Assert.Contains("203.0.113.10", log.DetailsJson);
    }

    [Fact]
    public void LoginSuccess_UsesTrustedActorAndReadPollingDoesNotCreateEvents()
    {
        var context = HttpContext("Auth", "Login", anonymous: true); context.User = Principal("previous-user");
        Assert.Null(HttpAudit.Event(context)); // Google continuation/anonymous response is not proof of a login.
        context.Features.Set(new AuditActor("new-user", "Người dùng"));
        Assert.Equal("new-user", HttpAudit.Event(context)!.ActorUserId);
        var read = HttpContext("SystemLog", "GetList"); read.Request.Method = "GET";
        Assert.Null(HttpAudit.Event(read));
        read.Response.StatusCode = 403; Assert.Equal("ACCESS_DENIED", HttpAudit.Event(read)!.EventType);
    }

    [Fact]
    public async Task ExceptionMiddleware_RecordsFinal500ExactlyOnceWithSanitizedStack()
    {
        var audit = new RecordingAudit(); var context = HttpContext("Users", "UpdateAccount");
        var request = new RequestLoggingMiddleware(_ => throw new InvalidOperationException("private-error-message"), NullLogger<RequestLoggingMiddleware>.Instance, audit);
        var errors = new ExceptionHandlingMiddleware(request.InvokeAsync, NullLogger<ExceptionHandlingMiddleware>.Instance, audit);
        await errors.InvokeAsync(context);
        var log = Assert.Single(audit.Logs); Assert.Equal("SYSTEM_ERROR", log.EventType); Assert.Equal(500, log.StatusCode);
        Assert.NotNull(log.DurationMilliseconds);
        Assert.Contains("stackTrace", log.DetailsJson); Assert.DoesNotContain("private-error-message", log.DetailsJson);
    }

    [Fact]
    public async Task SystemLogQuery_SupportsAscendingAndDescendingSortAcrossPagesAndCursor()
    {
        var options = Options();
        var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var db = new AuditTestContext(options);
        for (var i = 1; i <= 5; i++)
        {
            var entry = AuditLog.Create($"EV_{i}", $"Message {i}", category: SystemLogCategory.System, level: SystemLogLevel.Information);
            entry.CreatedAtUtc = new DateTime(2026, 11, 1, 0, i, 0, DateTimeKind.Utc);
            db.SystemLogs.Add(entry);
        }
        await db.SaveChangesAsync();

        var repo = new SystemLogRepository(db, services.GetRequiredService<IServiceScopeFactory>(), NullLogger<SystemLogRepository>.Instance);
        var (ascPaged, total) = await repo.GetSystemLogPagedAsync(1, 2, new SystemLogFilters { SortDir = "asc" });
        Assert.Equal(5, total);
        Assert.Equal(new[] { "EV_1", "EV_2" }, ascPaged.Select(x => x.EventType));

        var (ascCursor, _) = await repo.GetSystemLogWithCursorAsync(ascPaged.Last().Id, 2, new SystemLogFilters { SortDir = "asc" });
        Assert.Equal(new[] { "EV_3", "EV_4" }, ascCursor.Select(x => x.EventType));

        var (descPaged, _) = await repo.GetSystemLogPagedAsync(1, 2, new SystemLogFilters { SortDir = "desc" });
        Assert.Equal(new[] { "EV_5", "EV_4" }, descPaged.Select(x => x.EventType));

        var validator = new GetSystemLogsValidator();
        validator.Validate(new GetSystemLogsQuery { SortDir = "ASC" });
        Assert.Throws<ValidationException>(() => validator.Validate(new GetSystemLogsQuery { SortDir = "sideways" }));
    }

    [Fact]
    public async Task IntegrationTimeout_RecordsServiceDurationAndActualAttemptWithoutPayload()
    {
        var audit = new RecordingAudit();
        await Assert.ThrowsAsync<TaskCanceledException>(() => ExternalAudit.RunAsync<string>(audit, "Gemini", "ModerateContent", () => throw new TaskCanceledException("Provider request timed out"), CancellationToken.None, attempt: 2));
        var log = Assert.Single(audit.Logs); Assert.Equal("Gemini", log.Source);
        using var json = JsonDocument.Parse(log.DetailsJson!);
        var data = json.RootElement.GetProperty("data");
        Assert.Equal("TIMEOUT", data.GetProperty("errorCode").GetString()); Assert.Equal(1, data.GetProperty("retryCount").GetInt32());
        Assert.Equal("Provider request timed out", data.GetProperty("errorDetail").GetString());
    }

    [Fact]
    public async Task AlreadyRecordedLoginFailure_IsNotInsertedAgainByExceptionMiddleware()
    {
        var audit = new RecordingAudit(); var context = HttpContext("Auth", "Login", anonymous: true);
        var error = new AppException(ErrorCode.InvalidCredentials); error.Data["SystemAudit.Recorded"] = true;
        await audit.WriteAsync(AuditLog.Create("LOGIN_FAILED", "Đăng nhập không thành công."));
        var middleware = new ExceptionHandlingMiddleware(_ => throw error, NullLogger<ExceptionHandlingMiddleware>.Instance, audit);
        await middleware.InvokeAsync(context);
        Assert.Single(audit.Logs); Assert.Equal(401, context.Response.StatusCode);
    }

    [Fact]
    public async Task UnavailableAuditDatabase_DoesNotReplaceTheSuccessfulLoginResponse()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddScoped<CampusJobDbContext>(_ => throw new InvalidOperationException("Log store unavailable"));
        services.AddSingleton<ISystemAudit, SystemAudit>();
        await using var provider = services.BuildServiceProvider();
        var context = HttpContext("Auth", "Login", anonymous: true);
        var middleware = new RequestLoggingMiddleware(current =>
        {
            current.Features.Set(new AuditActor("user", "Người dùng"));
            current.Response.StatusCode = 200;
            return Task.CompletedTask;
        }, NullLogger<RequestLoggingMiddleware>.Instance, provider.GetRequiredService<ISystemAudit>());
        await middleware.InvokeAsync(context);
        Assert.Equal(200, context.Response.StatusCode);
    }

    [Fact]
    public async Task RestoreFailure_RecordsMysqlCodeAndVerificationStep()
    {
        var audit = new RecordingAudit();
        var error = new MySqlRestoreException(RestoreStage.Verify, 1, new MySqlDiagnostic(1146, "42S02", 3), "jobs");
        await OperationAudit.RecordAsync(audit, "RESTORE", "FAILED", 8, "requester", exception: error);
        var log = Assert.Single(audit.Logs);
        Assert.Equal("RESTORE_FAILED", log.EventType);
        Assert.Equal(error.Message, log.Message);
        Assert.Contains("MYSQL_1146", log.DetailsJson);
        Assert.Contains("Verify", log.DetailsJson);
        Assert.Contains("jobs", log.DetailsJson);
    }

    [Fact]
    public async Task JobAndBackupLifecycle_UseCountsAndSeparateRequestedFromCompleted()
    {
        var audit = new RecordingAudit();
        await AuditJob.RunAsync(audit, "TestJob", () => Task.FromResult<int?>(4), CancellationToken.None);
        Assert.Equal(new[] { "JOB_STARTED", "JOB_COMPLETED" }, audit.Logs.Select(log => log.EventType));
        Assert.Contains("processedRecords", audit.Logs[1].DetailsJson);
        await OperationAudit.RecordAsync(audit, "BACKUP", "STARTED", 12, "requester");
        await OperationAudit.RecordAsync(audit, "BACKUP", "FAILED", 12, "requester", 500, exception: new TimeoutException());
        Assert.Equal("BACKUP_FAILED", audit.Logs.Last().EventType); Assert.Equal("requester", audit.Logs.Last().ActorUserId);
        Assert.DoesNotContain(audit.Logs, log => log.EventType == "BACKUP_COMPLETED");
    }

    private static DbContextOptions<CampusJobDbContext> Options() => new DbContextOptionsBuilder<CampusJobDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
    private static User User(string id) => new() { Id = id, Username = id, Email = id + "@example.test", RoleId = 1, AccountStatus = AccountStatus.Active };
    private static ClaimsPrincipal Principal(string id) => new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id)], "Test"));
    private static DefaultHttpContext HttpContext(string controller, string action, bool anonymous = false)
    {
        var context = new DefaultHttpContext(); context.Request.Path = "/api/test"; context.Request.Method = "POST";
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.10"); context.Response.Body = new MemoryStream();
        var metadata = new List<object> { new ControllerActionDescriptor { ControllerName = controller, ActionName = action } };
        if (anonymous) metadata.Add(new AllowAnonymousAttribute());
        context.SetEndpoint(new RouteEndpoint(_ => Task.CompletedTask, RoutePatternFactory.Parse("api/test/{id?}"), 0, new EndpointMetadataCollection(metadata), action));
        return context;
    }
    private sealed class RecordingAudit : ISystemAudit
    {
        public List<SystemLog> Logs { get; } = new();
        public Task WriteAsync(SystemLog log, CancellationToken cancellationToken = default) { Logs.Add(log); return Task.CompletedTask; }
    }
    private sealed class FailSave : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) => throw new InvalidOperationException("Save rejected");
    }
    private sealed class AuditTestContext(DbContextOptions<CampusJobDbContext> options, ISystemAudit? audit = null) : CampusJobDbContext(options, audit)
    {
        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder); builder.Entity<Job>().Ignore(row => row.Location); builder.Entity<Recruiter>().Ignore(row => row.Location); builder.Entity<JobSeeker>().Ignore(row => row.Location);
        }
    }
    public sealed class ControlledTransactions : IDbContextTransactionManager
    {
        public IDbContextTransaction? CurrentTransaction { get; private set; }
        public IDbContextTransaction BeginTransaction() => CurrentTransaction = new ControlledTransaction(this);
        public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.FromResult(BeginTransaction());
        public void CommitTransaction() => CurrentTransaction?.Commit();
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) { CommitTransaction(); return Task.CompletedTask; }
        public void RollbackTransaction() => CurrentTransaction?.Rollback();
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) { RollbackTransaction(); return Task.CompletedTask; }
        public void ResetState() => CurrentTransaction = null;
        public Task ResetStateAsync(CancellationToken cancellationToken = default) { ResetState(); return Task.CompletedTask; }
        private sealed class ControlledTransaction(ControlledTransactions owner) : IDbContextTransaction
        {
            public Guid TransactionId { get; } = Guid.NewGuid(); public bool SupportsSavepoints => false;
            public void Commit() { } public void Rollback() { }
            public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task RollbackAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
            public void Dispose() => owner.CurrentTransaction = null;
            public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
        }
    }
}
