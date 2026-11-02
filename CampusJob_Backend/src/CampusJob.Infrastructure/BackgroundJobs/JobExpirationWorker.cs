using CampusJob.Application.Features.Jobs.Commands.AutoCompleteOverdueApplications;
using CampusJob.Application.Features.Jobs.Commands.ExpireOverdueJobs;
using CampusJob.Application.Features.Jobs.Commands.SendPostJobReviewReminders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

public class JobExpirationWorker : BackgroundService
{
    private static readonly TimeSpan ScanInterval = TimeSpan.FromMinutes(5);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<JobExpirationWorker> _logger;
    public JobExpirationWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<JobExpirationWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("JobExpirationWorker started. Scan interval: {IntervalMinutes} minutes.", ScanInterval.TotalMinutes);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var expireHandler = scope.ServiceProvider.GetRequiredService<ExpireOverdueJobsHandler>();
                var expireResult = await expireHandler.HandleAsync(stoppingToken);
                if (expireResult.IsSuccess && expireResult.Value > 0)
                {
                    _logger.LogInformation(
                        "JobExpirationWorker transitioned {ExpiredCount} overdue OPEN job(s) to EXPIRED at {TimestampUtc}.",
                        expireResult.Value,
                        DateTime.UtcNow);
                }

                var autoCompleteHandler = scope.ServiceProvider.GetRequiredService<AutoCompleteOverdueApplicationsHandler>();
                var autoCompleteResult = await autoCompleteHandler.HandleAsync(cancellationToken: stoppingToken);
                if (autoCompleteResult.IsSuccess && autoCompleteResult.Value > 0)
                {
                    _logger.LogInformation(
                        "JobExpirationWorker auto-completed {AutoCompletedCount} overdue CONFIRMED application(s) after 72h at {TimestampUtc}.",
                        autoCompleteResult.Value,
                        DateTime.UtcNow);
                }

                var reminderHandler = scope.ServiceProvider.GetRequiredService<SendPostJobReviewRemindersHandler>();
                var reminderResult = await reminderHandler.HandleAsync(stoppingToken);
                if (reminderResult.IsSuccess && reminderResult.Value > 0)
                {
                    _logger.LogInformation(
                        "JobExpirationWorker queued {ReminderCount} post-job review reminder(s) at {TimestampUtc}.",
                        reminderResult.Value,
                        DateTime.UtcNow);
                }


            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while scanning and expiring overdue jobs.");
            }
            await Task.Delay(ScanInterval, stoppingToken);
        }
        _logger.LogInformation("JobExpirationWorker stopped.");
    }
}
