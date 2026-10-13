using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

public class NotificationOutboxWorker : BackgroundService
{
    private readonly ILogger<NotificationOutboxWorker> _logger;

    public NotificationOutboxWorker(ILogger<NotificationOutboxWorker> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("NotificationOutboxWorker started.");
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
    }
}
