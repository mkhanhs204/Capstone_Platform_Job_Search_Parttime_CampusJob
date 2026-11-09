using CampusJob.Application.Features.CandidateEvaluations.Commands.ProcessAiScreeningTasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

public class AIScreeningWorker : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AIScreeningWorker> _logger;
    private readonly ISystemAudit? _audit;
    private readonly string _workerId = $"ai-screening-{Environment.MachineName}-{Guid.NewGuid():N}"[..36];

    public AIScreeningWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<AIScreeningWorker> logger,
        ISystemAudit? audit = null)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _audit = audit;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "AIScreeningWorker ({WorkerId}) started. Poll interval: {IntervalSeconds} seconds.",
            _workerId,
            PollInterval.TotalSeconds);
        if (_audit is not null) await _audit.WriteAsync(AuditLog.Create("WORKER_STARTED", "Worker đã khởi động và đang chờ xử lý.",
            new { job = nameof(AIScreeningWorker), workerId = _workerId }, metadata: new(Source: nameof(AIScreeningWorker))));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var handler = scope.ServiceProvider.GetRequiredService<ProcessAiScreeningTasksHandler>();
                var result = await handler.HandleAsync(_workerId, batchSize: 10, stoppingToken);

                if (result.IsSuccess && result.Value > 0)
                {
                    _logger.LogInformation(
                        "AIScreeningWorker ({WorkerId}) completed {CompletedCount} AI screening task(s) at {TimestampUtc}.",
                        _workerId,
                        result.Value,
                        DateTime.UtcNow);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An unexpected error occurred in AIScreeningWorker ({WorkerId}).", _workerId);
            }

            await Task.Delay(PollInterval, stoppingToken);
        }

        _logger.LogInformation("AIScreeningWorker ({WorkerId}) stopped.", _workerId);
    }
}
