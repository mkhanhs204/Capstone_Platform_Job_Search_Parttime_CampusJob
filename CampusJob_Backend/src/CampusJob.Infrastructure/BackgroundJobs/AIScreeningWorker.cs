using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

public class AIScreeningWorker : BackgroundService
{
    private readonly ILogger<AIScreeningWorker> _logger;

    public AIScreeningWorker(ILogger<AIScreeningWorker> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("AIScreeningWorker started.");
        while (!stoppingToken.IsCancellationRequested)
        {
            // Process pending applications needing AI screening
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }
    }
}
