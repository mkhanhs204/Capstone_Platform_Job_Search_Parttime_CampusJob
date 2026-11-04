using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

public class AIScreeningWorker : BackgroundService
{
    private readonly ILogger<AIScreeningWorker> _logger;
    private readonly ISystemAudit? _audit;

    public AIScreeningWorker(ILogger<AIScreeningWorker> logger, ISystemAudit? audit = null)
    {
        _logger = logger;
        _audit = audit;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("AIScreeningWorker started.");
        if (_audit is not null) await _audit.WriteAsync(AuditLog.Create("WORKER_STARTED", "Worker đã khởi động và đang chờ xử lý.",
            new { job = nameof(AIScreeningWorker), processingImplemented = false }, metadata: new(Source: nameof(AIScreeningWorker))));
        while (!stoppingToken.IsCancellationRequested)
        {
            // Process pending applications needing AI screening
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }
    }
}
