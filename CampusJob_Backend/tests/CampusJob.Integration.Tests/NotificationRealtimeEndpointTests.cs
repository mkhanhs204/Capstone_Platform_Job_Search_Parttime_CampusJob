using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.API.Middleware;
using CampusJob.API.Services;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Application.Features.Notifications.Commands.BroadcastNotification;
using CampusJob.Application.Features.Notifications.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using CampusJob.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace CampusJob.Integration.Tests;

public sealed class NotificationRealtimeEndpointTests : IAsyncLifetime
{
    private const string Key = "Notifications_Only_Test_Signing_Key_Not_A_Production_Secret_1234567890";
    private static readonly DateTime Now = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SecretKey"] = Key, ["Jwt:Issuer"] = "notification-tests", ["Jwt:Audience"] = "notification-tests"
        });
        builder.Services.AddControllers().AddApplicationPart(typeof(AdminNotificationsController).Assembly);
        builder.Services.AddJwtAuthentication(builder.Configuration);
        builder.Services.AddTestJwtSession();
        builder.Services.AddCustomAuthorization();
        builder.Services.AddCustomSignalR();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        var database = Guid.NewGuid().ToString("N");
        builder.Services.AddDbContext<CampusJobDbContext>(options => options.UseInMemoryDatabase(database));
        builder.Services.AddInMemoryNotificationDispatch();
        builder.Services.AddSingleton<IClock>(new FixedClock());
        _app = builder.Build();
        _app.UseMiddleware<ExceptionHandlingMiddleware>();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();
        _app.MapCustomSignalRHubs();
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var seeker = new Role { Id = 1, Name = "JOBSEEKER" };
            var recruiter = new Role { Id = 2, Name = "RECRUITER" };
            var manager = new Role { Id = 3, Name = "MANAGER" };
            var admin = new Role { Id = 4, Name = "ADMIN" };
            db.Users.AddRange(
                User("seeker-a", seeker), User("seeker-b", seeker), User("recruiter", recruiter), User("manager", manager),
                User("admin", admin), User("another-admin", admin), User("pending", seeker, AccountStatus.PendingVerification),
                User("blocked", seeker, AccountStatus.Blocked), User("suspended", seeker, AccountStatus.Suspended),
                User("inactive", seeker, AccountStatus.Deactivated));
            await db.SaveChangesAsync();
        }
        await _app.StartAsync();
        _client = new HttpClient { BaseAddress = new Uri(_app.Urls.Single()) };
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_app is not null) await _app.DisposeAsync();
    }

    [Theory]
    [InlineData("anonymous")]
    [InlineData("invalid")]
    [InlineData("expired")]
    public async Task HubRejectsUnauthenticatedOrExpiredTokens(string kind)
    {
        if (kind != "anonymous")
            _client.DefaultRequestHeaders.Authorization = new("Bearer", kind == "invalid" ? "invalid" : Token("seeker-a", expired: true));
        using var result = await _client.PostAsync("/hubs/notifications/negotiate?negotiateVersion=1", null);
        Assert.Equal(HttpStatusCode.Unauthorized, result.StatusCode);
    }

    [Theory]
    [InlineData("JOBSEEKER")]
    [InlineData("RECRUITER")]
    [InlineData("MANAGER")]
    [InlineData("ADMIN")]
    public async Task HubAcceptsAuthenticatedRoles(string role)
    {
        _client.DefaultRequestHeaders.Authorization = new("Bearer", Token("user", role));
        using var result = await _client.PostAsync("/hubs/notifications/negotiate?negotiateVersion=1", null);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
    }

    [Theory]
    [InlineData("JoinUserGroup", "seeker-b")]
    [InlineData("LeaveUserGroup", "seeker-b")]
    [InlineData("JoinUserGroup", " seeker-a ")]
    [InlineData("JoinUserGroup", "")]
    public async Task ClientCannotManageAnotherIdentityGroup(string method, string requestedUser)
    {
        using var socket = await ConnectAsync("seeker-a");
        var response = await socket.InvokeAsync(method, requestedUser);
        Assert.True(response.TryGetProperty("error", out _));
        // A failed invocation must not remove the automatically assigned owner group.
        await PublishAsync("seeker-a", "owner-marker");
        Assert.Equal("owner-marker", (await socket.NextAsync()).GetProperty("arguments")[0].GetProperty("eventId").GetString());
        await PublishAsync("seeker-b", "other-user");
        await PublishAsync("seeker-a", "second-owner-marker");
        Assert.Equal("second-owner-marker", (await socket.NextAsync()).GetProperty("arguments")[0].GetProperty("eventId").GetString());
    }

    [Fact]
    public async Task OwnGroupMethodsRemainCompatibleAndReconnectRestoresMembership()
    {
        using (var socket = await ConnectAsync("seeker-a"))
        {
            Assert.False((await socket.InvokeAsync("JoinUserGroup", "seeker-a")).TryGetProperty("error", out _));
            Assert.False((await socket.InvokeAsync("LeaveUserGroup", "seeker-a")).TryGetProperty("error", out _));
            await PublishAsync("seeker-a", "while-left");
            Assert.False((await socket.InvokeAsync("JoinUserGroup", "seeker-a")).TryGetProperty("error", out _));
            await PublishAsync("seeker-a", "after-join");
            Assert.Equal("after-join", (await socket.NextAsync()).GetProperty("arguments")[0].GetProperty("eventId").GetString());
        }
        using var reconnected = await ConnectAsync("seeker-a");
        await PublishAsync("seeker-a", "after-reconnect");
        Assert.Equal("after-reconnect", (await reconnected.NextAsync()).GetProperty("arguments")[0].GetProperty("eventId").GetString());
    }

    [Theory]
    [InlineData("JOBSEEKER", 3)]
    [InlineData("RECRUITER", 1)]
    [InlineData("MANAGER", 1)]
    [InlineData("ALL", 5)]
    public async Task BroadcastRealtimeRecipientsExactlyMatchPersistedRecipients(string targetRole, int count)
    {
        var identities = new[] { ("seeker-a", "JOBSEEKER"), ("recruiter", "RECRUITER"), ("manager", "MANAGER"), ("admin", "ADMIN"), ("blocked", "JOBSEEKER") };
        var sockets = new List<HubSocket>();
        try
        {
            foreach (var (id, role) in identities) sockets.Add(await ConnectAsync(id, role));
            AuthenticateAdmin();
            using var response = await _client.PostAsJsonAsync("/api/admin/notifications/broadcast", new
                { title = "Test announcement", content = "Persisted test announcement", targetRole, notificationType = "SYSTEM" });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(count, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalSent").GetInt32());
            using (var worker = new NotificationOutboxWorker(_app.Services.GetRequiredService<IServiceScopeFactory>(),
                NullLogger<NotificationOutboxWorker>.Instance, Options.Create(new NotificationOutboxOptions { EnableEmailDelivery = false })))
                Assert.Equal(count, await worker.RunOnceAsync());
            await using var scope = _app.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var notifications = await db.Notifications.AsNoTracking().ToListAsync();
            Assert.Equal(count, notifications.Count);
            Assert.DoesNotContain(notifications, n => n.UserId is "admin" or "another-admin" or "blocked" or "inactive" or "suspended");
            for (var i = 0; i < identities.Length; i++)
            {
                var id = identities[i].Item1;
                var stored = notifications.SingleOrDefault(n => n.UserId == id);
                await PublishAsync(id, "barrier");
                var data = (await sockets[i].NextAsync()).GetProperty("arguments")[0];
                if (stored is null)
                    Assert.Equal("barrier", data.GetProperty("eventId").GetString());
                else
                {
                    Assert.Equal($"notification:{stored.Id}", data.GetProperty("eventId").GetString());
                    Assert.Equal(stored.Id, data.GetProperty("id").GetInt64());
                    Assert.Equal(stored.Title, data.GetProperty("title").GetString());
                    Assert.Equal(stored.Content, data.GetProperty("message").GetString());
                    Assert.Equal("SYSTEM", data.GetProperty("notificationType").GetString());
                    Assert.Equal(Now, data.GetProperty("timestamp").GetDateTime());
                    Assert.Equal(targetRole, data.GetProperty("payload").GetProperty("targetRole").GetString());
                    Assert.False(stored.IsRead);
                }
            }
        }
        finally { foreach (var socket in sockets) socket.Dispose(); }
    }

    [Fact]
    public async Task OfflineRecipientKeepsNotificationAndRepeatedPublishKeepsIdentity()
    {
        AuthenticateAdmin();
        using var response = await _client.PostAsJsonAsync("/api/admin/notifications/broadcast", new
            { title = "Offline test", content = "Still available in the inbox", targetRole = "RECRUITER" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
        var stored = await db.Notifications.SingleAsync();
        Assert.Equal("recruiter", stored.UserId);
        using (var worker = new NotificationOutboxWorker(_app.Services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<NotificationOutboxWorker>.Instance, Options.Create(new NotificationOutboxOptions { EnableEmailDelivery = false })))
            Assert.Equal(1, await worker.RunOnceAsync());
        var dispatched = await db.NotificationOutboxes.AsNoTracking().SingleAsync();
        Assert.Equal(NotificationOutboxDeliveryStatus.Sent, dispatched.DeliveryStatus);
        Assert.Equal(stored.Id, dispatched.NotificationId);
        using var socket = await ConnectAsync("recruiter", "RECRUITER");
        var notifier = scope.ServiceProvider.GetRequiredService<IRealtimeNotifier>();
        var notification = new RealtimeNotificationEvent($"notification:{stored.Id}", stored.Id, stored.NotificationType, stored.Title, stored.Content, stored.CreatedAtUtc);
        await notifier.SendNotificationToUserAsync(stored.UserId, notification);
        await notifier.SendNotificationToUserAsync(stored.UserId, notification);
        var first = (await socket.NextAsync()).GetProperty("arguments")[0];
        var second = (await socket.NextAsync()).GetProperty("arguments")[0];
        Assert.Equal(first.GetProperty("eventId").GetString(), second.GetProperty("eventId").GetString());
        Assert.Equal(1, await db.Notifications.CountAsync());
        Assert.False(stored.IsRead);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("JOBSEEKER", HttpStatusCode.Forbidden)]
    [InlineData("RECRUITER", HttpStatusCode.Forbidden)]
    [InlineData("MANAGER", HttpStatusCode.Forbidden)]
    public async Task BroadcastRequiresAdministrator(string? role, HttpStatusCode expected)
    {
        if (role is not null) _client.DefaultRequestHeaders.Authorization = new("Bearer", Token("seeker-a", role));
        using var response = await _client.PostAsJsonAsync("/api/admin/notifications/broadcast", new { title = "Test", content = "Content" });
        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("ADMIN")]
    [InlineData("RECRUTER")]
    public async Task UnknownRoleCannotSilentlyBecomeAllRecipients(string targetRole)
    {
        AuthenticateAdmin();
        using var response = await _client.PostAsJsonAsync("/api/admin/notifications/broadcast", new { title = "Test", content = "Content", targetRole });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(9002, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("Code").GetInt32());
        await using var scope = _app.Services.CreateAsyncScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<CampusJobDbContext>().Notifications.AnyAsync());
    }

    private void AuthenticateAdmin() => _client.DefaultRequestHeaders.Authorization = new("Bearer", Token("admin", "ADMIN"));
    private static User User(string id, Role role, AccountStatus status = AccountStatus.Active) =>
        new() { Id = id, Username = id, Email = id + "@example.test", Role = role, AccountStatus = status };
    private static string Token(string id, string role = "JOBSEEKER", bool expired = false) => new JwtSecurityTokenHandler().WriteToken(
        new JwtSecurityToken("notification-tests", "notification-tests", TestJwtSessionHelper.CreateClaims(id, role),
            DateTime.UtcNow.AddHours(-2), expired ? DateTime.UtcNow.AddHours(-1) : DateTime.UtcNow.AddHours(1),
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256)));
    private async Task<HubSocket> ConnectAsync(string id, string role = "JOBSEEKER")
    {
        var uri = new UriBuilder(_client.BaseAddress!) { Scheme = "ws", Path = "/hubs/notifications", Query = "access_token=" + Token(id, role) };
        var socket = new HubSocket();
        await socket.ConnectAsync(uri.Uri);
        return socket;
    }
    private async Task PublishAsync(string userId, string eventId)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IRealtimeNotifier>().SendNotificationToUserAsync(userId,
            new(eventId, 0, "TEST", "Marker", "Marker message", Now));
    }
    private sealed class FixedClock : IClock { public DateTime UtcNow => Now; }

    // Speak SignalR's JSON framing over a real WebSocket without additional test dependencies.
    private sealed class HubSocket : IDisposable
    {
        private readonly ClientWebSocket _socket = new();
        private readonly Queue<string> _frames = new();
        private string _pending = "";
        private int _invocation;
        public async Task ConnectAsync(Uri uri)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await _socket.ConnectAsync(uri, timeout.Token);
            await SendAsync("{\"protocol\":\"json\",\"version\":1}");
            Assert.False((await NextAsync()).TryGetProperty("error", out _));
            // Wait for OnConnectedAsync before starting recipient assertions.
            await InvokeAsync("ConnectionReadyBarrier", "");
        }
        public async Task<JsonElement> InvokeAsync(string target, string argument)
        {
            var id = (++_invocation).ToString();
            await SendAsync(JsonSerializer.Serialize(new { type = 1, invocationId = id, target, arguments = new[] { argument } }));
            var response = await NextAsync();
            Assert.Equal(3, response.GetProperty("type").GetInt32());
            Assert.Equal(id, response.GetProperty("invocationId").GetString());
            return response;
        }
        private async Task SendAsync(string json)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await _socket.SendAsync(Encoding.UTF8.GetBytes(json + '\u001e'), WebSocketMessageType.Text, true, timeout.Token);
        }
        public async Task<JsonElement> NextAsync()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (true)
            {
                while (_frames.Count > 0)
                {
                    using var frame = JsonDocument.Parse(_frames.Dequeue());
                    if (frame.RootElement.TryGetProperty("type", out var type) && type.GetInt32() == 6) continue;
                    return frame.RootElement.Clone();
                }
                var buffer = new byte[8192];
                var result = await _socket.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token);
                Assert.NotEqual(WebSocketMessageType.Close, result.MessageType);
                _pending += Encoding.UTF8.GetString(buffer, 0, result.Count);
                int end;
                while ((end = _pending.IndexOf('\u001e')) >= 0)
                {
                    _frames.Enqueue(_pending[..end]);
                    _pending = _pending[(end + 1)..];
                }
            }
        }
        public void Dispose() => _socket.Dispose();
    }
}
