using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

public class OfferExpirationWorker : BackgroundService
{
    private readonly ILogger<OfferExpirationWorker> _logger;
    private readonly ISystemAudit? _audit;

    public OfferExpirationWorker(ILogger<OfferExpirationWorker> logger, ISystemAudit? audit = null)
    {
        _logger = logger;
        _audit = audit;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("OfferExpirationWorker started.");
        if (_audit is not null) await _audit.WriteAsync(AuditLog.Create("WORKER_STARTED", "Worker đã khởi động và đang chờ xử lý.",
            new { job = nameof(OfferExpirationWorker), processingImplemented = false }, metadata: new(Source: nameof(OfferExpirationWorker))));
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }
    }
}
