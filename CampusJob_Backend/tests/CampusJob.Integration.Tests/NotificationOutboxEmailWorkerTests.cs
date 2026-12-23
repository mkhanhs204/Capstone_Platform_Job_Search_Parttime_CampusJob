using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Integrations.Resend;
using CampusJob.Infrastructure.Integrations.Smtp;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CampusJob.Integration.Tests;

public class NotificationOutboxEmailWorkerTests
{
    private static readonly DateTime BaseTimeUtc = new(2026, 11, 9, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task RunOnceAsync_DispatchesPendingOutboxViaSignalRAndEmail_AndMarksAsSent()
    {
        await using var harness = new OutboxTestHarness();

        var role = new Role { Id = 1, Name = "JOBSEEKER" };
        var seeker = new User
        {
            Id = "seeker-01",
            Username = "seeker01",
            FullName = "Nguyễn Văn A",
            Email = "seeker01@student.edu.vn",
            AccountStatus = AccountStatus.Active,
            RoleId = 1
        };

        harness.Db.Roles.Add(role);
        harness.Db.Users.Add(seeker);

        var inAppNotif = new Notification
        {
            Id = 10,
            UserId = "seeker-01",
            NotificationType = "JOB_OFFER_RECEIVED",
            Title = "New job offer",
            Content = "You received an offer for 'Gia sư Toán lớp 10'.",
            IsRead = false,
            CreatedAtUtc = BaseTimeUtc
        };

        var outbox = new NotificationOutbox
        {
            Id = 100,
            EventKey = "APP_STATUS:55:OFFERED",
            EventType = "APPLICATION_OFFERED",
            RecipientUserId = "seeker-01",
            ApplicationId = 55,
            Payload = """{"applicationId":55,"jobId":12,"jobTimeSlotId":34,"newStatus":"OFFERED"}""",
            DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
            CreatedAtUtc = BaseTimeUtc
        };

        harness.Db.Notifications.Add(inAppNotif);
        CampusJob.Application.Features.Notifications.NotificationOutboxEvent.Bind(inAppNotif, outbox);
        harness.Db.NotificationOutboxes.Add(outbox);
        await harness.Db.SaveChangesAsync();

        var sentCount = await harness.Worker.RunOnceAsync();

        Assert.Equal(1, sentCount);

        // Kiểm tra SignalR Realtime đã được đẩy
        var realtimeMsg = Assert.Single(harness.RealtimeNotifier.SentMessages);
        Assert.Equal("seeker-01", realtimeMsg.UserId);
        Assert.Equal("New job offer", realtimeMsg.Title);
        Assert.Equal("You received an offer for 'Gia sư Toán lớp 10'.", realtimeMsg.Message);
        Assert.NotNull(realtimeMsg.Payload);

        // Kiểm tra Email đã được gửi
        var emailMsg = Assert.Single(harness.EmailSender.SentEmails);
        Assert.Equal("seeker01@student.edu.vn", emailMsg.To);
        Assert.Equal("[CampusJob] New job offer", emailMsg.Subject);
        Assert.Contains("Nguyễn Văn A", emailMsg.HtmlBody);
        Assert.Contains("Gia sư Toán lớp 10", emailMsg.HtmlBody);

        // Kiểm tra trạng thái bản ghi trong DB đã chuyển sang SENT
        var updatedOutbox = await harness.Db.NotificationOutboxes.AsNoTracking().SingleAsync(o => o.Id == 100);
        Assert.Equal(NotificationOutboxDeliveryStatus.Sent, updatedOutbox.DeliveryStatus);
        Assert.Equal(BaseTimeUtc, updatedOutbox.DeliveredAtUtc);
        Assert.Equal(1, updatedOutbox.AttemptCount);
        Assert.Null(updatedOutbox.NextAttemptAtUtc);
        Assert.Null(updatedOutbox.LastError);
    }

    [Fact]
    public async Task RunOnceAsync_WhenDeliveryFails_SchedulesExponentialBackoff_1m_5m_15m_AndStopsAfterMaxRetries()
    {
        await using var harness = new OutboxTestHarness();
        harness.EmailSender.ShouldFail = true;

        var role = new Role { Id = 1, Name = "RECRUITER" };
        var recruiter = new User
        {
            Id = "recruiter-01",
            Username = "recruiter01",
            FullName = "Công ty ABC",
            Email = "hr@abc.vn",
            AccountStatus = AccountStatus.Active,
            RoleId = 1
        };

        var outbox = new NotificationOutbox
        {
            Id = 200,
            EventKey = "REVIEW_REMINDER:88",
            EventType = "POST_JOB_REVIEW_REMINDER",
            RecipientUserId = "recruiter-01",
            ApplicationId = 88,
            Payload = """{"applicationId":88,"jobId":20}""",
            DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
            CreatedAtUtc = BaseTimeUtc
        };

        harness.Db.Roles.Add(role);
        harness.Db.Users.Add(recruiter);
        var inAppNotif = new Notification { UserId = recruiter.Id, NotificationType = "REVIEW_REMINDER", Title = "Review reminder", Content = "Please review the completed job.", CreatedAtUtc = BaseTimeUtc };
        harness.Db.Notifications.Add(inAppNotif);
        CampusJob.Application.Features.Notifications.NotificationOutboxEvent.Bind(inAppNotif, outbox);
        harness.Db.NotificationOutboxes.Add(outbox);
        await harness.Db.SaveChangesAsync();

        // Lần thử 1 thất bại -> AttemptCount = 1, NextAttemptAtUtc = +1 phút
        var sent1 = await harness.Worker.RunOnceAsync();
        Assert.Equal(0, sent1);
        var state1 = await harness.Db.NotificationOutboxes.AsNoTracking().SingleAsync(o => o.Id == 200);
        Assert.Equal(NotificationOutboxDeliveryStatus.Failed, state1.DeliveryStatus);
        Assert.Equal(1, state1.AttemptCount);
        Assert.Equal(BaseTimeUtc.AddMinutes(1), state1.NextAttemptAtUtc);
        Assert.Equal("EMAIL_DELIVERY_FAILED", state1.LastError);

        // Chạy lại ngay khi chưa đến hạn 1 phút -> Không quét bản ghi này
        harness.Clock.Now = BaseTimeUtc.AddSeconds(30);
        await harness.Worker.RunOnceAsync();
        var stateBeforeDue = await harness.Db.NotificationOutboxes.AsNoTracking().SingleAsync(o => o.Id == 200);
        Assert.Equal(1, stateBeforeDue.AttemptCount);

        // Lần thử 2 thất bại (tại +1 phút) -> AttemptCount = 2, NextAttemptAtUtc = +5 phút
        harness.Clock.Now = BaseTimeUtc.AddMinutes(1);
        await harness.Worker.RunOnceAsync();
        var state2 = await harness.Db.NotificationOutboxes.AsNoTracking().SingleAsync(o => o.Id == 200);
        Assert.Equal(2, state2.AttemptCount);
        Assert.Equal(harness.Clock.Now.AddMinutes(5), state2.NextAttemptAtUtc);

        // Lần thử 3 thất bại (tại +6 phút) -> AttemptCount = 3, NextAttemptAtUtc = +15 phút
        harness.Clock.Now = state2.NextAttemptAtUtc!.Value;
        await harness.Worker.RunOnceAsync();
        var state3 = await harness.Db.NotificationOutboxes.AsNoTracking().SingleAsync(o => o.Id == 200);
        Assert.Equal(3, state3.AttemptCount);
        Assert.Equal(harness.Clock.Now.AddMinutes(15), state3.NextAttemptAtUtc);

        // Lần thử 4 thất bại (hết 3 lần retry) -> AttemptCount = 4, NextAttemptAtUtc = null (dừng retry vĩnh viễn)
        harness.Clock.Now = state3.NextAttemptAtUtc!.Value;
        await harness.Worker.RunOnceAsync();
        var stateTerminal = await harness.Db.NotificationOutboxes.AsNoTracking().SingleAsync(o => o.Id == 200);
        Assert.Equal(NotificationOutboxDeliveryStatus.Failed, stateTerminal.DeliveryStatus);
        Assert.Equal(4, stateTerminal.AttemptCount);
        Assert.Null(stateTerminal.NextAttemptAtUtc);
        Assert.Single(harness.RealtimeNotifier.SentMessages);
    }

    [Theory]
    [InlineData("APPLICATION_OFFERED", "Bạn nhận được lời mời làm việc mới!")]
    [InlineData("OFFER_CONFIRMED", "Cập nhật xác nhận ca làm việc")]
    [InlineData("OFFER_DECLINED", "Cập nhật từ chối lời mời làm việc")]
    [InlineData("AUTO_CANCELLED_CONFLICT", "Tự động hủy đơn ứng tuyển trùng ca")]
    [InlineData("APPLICATION_OFFER_EXPIRED", "Lời mời làm việc đã hết hạn")]
    [InlineData("APPLICATION_COMPLETED", "Xác nhận hoàn thành ca làm việc")]
    [InlineData("POST_JOB_REVIEW_REMINDER", "Nhắc nhở đánh giá ứng viên sau ca làm")]
    [InlineData("APPLICATION_REJECTED", "Cập nhật kết quả ứng tuyển")]
    [InlineData("APPLICATION_NO_SHOW", "Ghi nhận vắng mặt ca làm việc (No-Show)")]
    [InlineData("APPLICATION_WITHDRAWN", "Ứng viên đã rút đơn ứng tuyển")]
    [InlineData("CANDIDATE_REVIEW_RECEIVED", "Bạn nhận được đánh giá mới từ Nhà tuyển dụng!")]
    public void Formatter_GeneratesVietnameseTitleAndHtmlBodyForAllEventTypes(string eventType, string expectedTitle)
    {
        var outbox = new NotificationOutbox
        {
            Id = 1,
            EventKey = $"KEY:{eventType}",
            EventType = eventType,
            RecipientUserId = "user-1",
            ApplicationId = 10,
            Payload = """{"applicationId":10,"jobId":99,"rating":5}"""
        };

        var formatted = NotificationOutboxMessageFormatter.Format(outbox);

        Assert.Equal(expectedTitle, formatted.Title);
        Assert.False(string.IsNullOrWhiteSpace(formatted.Message));
        Assert.Equal($"[CampusJob] {expectedTitle}", formatted.EmailSubject);
        Assert.Contains(eventType, formatted.EmailHtmlBody);
    }

    [Fact]
    public void DependencyInjection_RegistersOutboxOptionsAndSupportsSmtpToggle()
    {
        var defaultServices = new ServiceCollection();
        defaultServices.AddLogging();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:MyCnn"] = "Server=localhost;Database=unused;"
        });
        defaultServices.AddInfrastructure(config.Build());
        using var defaultProvider = defaultServices.BuildServiceProvider();

        var options = defaultProvider.GetRequiredService<IOptions<NotificationOutboxOptions>>().Value;
        Assert.True(options.Enabled);
        Assert.Equal(30, options.PollIntervalSeconds);
        Assert.Equal(50, options.BatchSize);
        Assert.Equal(3, options.MaxAttempts);
        Assert.IsType<ResendEmailSender>(defaultProvider.GetRequiredService<IEmailSender>());
        Assert.Single(defaultServices, d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(NotificationOutboxWorker));

        // Khi bật Smtp:Enabled = true -> sử dụng SmtpEmailSender (Gmail SMTP)
        var smtpServices = new ServiceCollection();
        smtpServices.AddLogging();
        smtpServices.AddInfrastructure(config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Smtp:Enabled"] = "true",
            ["Smtp:Host"] = "smtp.gmail.com",
            ["Smtp:Port"] = "587",
            ["Smtp:Username"] = "campusjob@gmail.com",
            ["Smtp:Password"] = "app-password"
        }).Build());
        using var smtpProvider = smtpServices.BuildServiceProvider();
        Assert.IsType<SmtpEmailSender>(smtpProvider.GetRequiredService<IEmailSender>());
    }

    private sealed class OutboxTestHarness : IAsyncDisposable
    {
        public CampusJobDbContext Db { get; }
        public ServiceProvider Provider { get; }
        public FakeClock Clock { get; } = new() { Now = BaseTimeUtc };
        public FakeRealtimeNotifier RealtimeNotifier { get; } = new();
        public FakeEmailSender EmailSender { get; } = new();
        public NotificationOutboxWorker Worker { get; }

        public OutboxTestHarness()
        {
            var dbName = Guid.NewGuid().ToString();
            var dbOptions = new DbContextOptionsBuilder<CampusJobDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options;

            Db = new CampusJobDbContext(dbOptions);

            var services = new ServiceCollection();
            services.AddLogging();
            services.AddScoped(_ => new CampusJobDbContext(dbOptions));
            services.AddSingleton<IClock>(Clock);
            services.AddSingleton<IRealtimeNotifier>(RealtimeNotifier);
            services.AddSingleton<IEmailSender>(EmailSender);
            services.AddInMemoryNotificationDispatch();

            Provider = services.BuildServiceProvider();
            Worker = new NotificationOutboxWorker(
                Provider.GetRequiredService<IServiceScopeFactory>(),
                NullLogger<NotificationOutboxWorker>.Instance,
                Options.Create(new NotificationOutboxOptions
                {
                    Enabled = true,
                    PollIntervalSeconds = 30,
                    BatchSize = 50,
                    MaxAttempts = 3,
                    EnableRealtimeDelivery = true,
                    EnableEmailDelivery = true
                }),
                audit: null,
                clock: Clock);
        }

        public async ValueTask DisposeAsync()
        {
            Worker.Dispose();
            await Db.DisposeAsync();
            await Provider.DisposeAsync();
        }
    }

    private sealed class FakeClock : IClock
    {
        public DateTime Now { get; set; }
        public DateTime UtcNow => Now;
    }

    private sealed class FakeRealtimeNotifier : IRealtimeNotifier
    {
        public List<(string UserId, string Title, string Message, object? Payload)> SentMessages { get; } = new();

        public Task SendNotificationToUserAsync(
            string userId,
            CampusJob.Application.Features.Notifications.DTOs.RealtimeNotificationEvent notification,
            CancellationToken cancellationToken = default)
        {
            SentMessages.Add((userId, notification.Title, notification.Message, notification.Payload));
            return Task.CompletedTask;
        }

        public Task BroadcastMessageAsync(string groupName, string eventName, object message, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task BroadcastNotificationAsync(string title, string message, object? payload = null, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public bool ShouldFail { get; set; }
        public List<(string To, string Subject, string HtmlBody)> SentEmails { get; } = new();

        public Task SendEmailAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
        {
            if (ShouldFail)
            {
                throw new InvalidOperationException("Simulated SMTP error");
            }

            SentEmails.Add((to, subject, htmlBody));
            return Task.CompletedTask;
        }

        public Task SendOtpEmailAsync(string to, string? recipientName, string otpCode, OtpPurpose purpose, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}
