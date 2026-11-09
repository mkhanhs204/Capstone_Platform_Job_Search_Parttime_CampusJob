using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

public class NotificationOutboxWorker : BackgroundService
{
    private readonly ILogger<NotificationOutboxWorker> _logger;
    private readonly ISystemAudit? _audit;

    public NotificationOutboxWorker(ILogger<NotificationOutboxWorker> logger, ISystemAudit? audit = null)
    {
        _logger = logger;
        _audit = audit;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("NotificationOutboxWorker started.");
        if (_audit is not null) await _audit.WriteAsync(AuditLog.Create("WORKER_STARTED", "Worker đã khởi động và đang chờ xử lý.",
            new { job = nameof(NotificationOutboxWorker), processingImplemented = false }, metadata: new(Source: nameof(NotificationOutboxWorker))));
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
    }
}
