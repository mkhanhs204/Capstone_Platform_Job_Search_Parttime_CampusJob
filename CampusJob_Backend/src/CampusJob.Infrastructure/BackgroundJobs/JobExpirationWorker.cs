using CampusJob.Application.Features.Jobs.Commands.AutoCompleteOverdueApplications;
using CampusJob.Application.Features.Jobs.Commands.ExpireOverdueJobs;
using CampusJob.Application.Features.Jobs.Commands.SendPostJobReviewReminders;
using CampusJob.Application.Features.Jobs.Queries.GetAutoCompletionCandidates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.BackgroundJobs;

public class JobExpirationWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<JobExpirationWorker> logger,
    IOptions<ApplicationAutoCompletionOptions> options) : BackgroundService
{
    private static readonly TimeSpan ScanInterval = TimeSpan.FromMinutes(5);
    private readonly ApplicationAutoCompletionOptions _options = options.Value;
    private long _autoCompletionAfterId;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "JobExpirationWorker started. Scan interval: {IntervalMinutes} minutes. Automatic completion enabled: {AutomaticCompletionEnabled}; batch size: {BatchSize}.",
            ScanInterval.TotalMinutes, _options.Enabled, _options.BatchSize);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunOnceAsync(stoppingToken);
                await Task.Delay(ScanInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally { logger.LogInformation("JobExpirationWorker stopped."); }
    }

    // Infrastructure entry point for a single scheduled pass; never exposed as an HTTP action.
    public async Task RunOnceAsync(CancellationToken cancellationToken = default)
    {
        await RunStepAsync("job expiration", ExpireJobsAsync, cancellationToken);
        await RunStepAsync("automatic application completion", CompleteApplicationsAsync, cancellationToken);
        await RunStepAsync("post-job review reminders", SendRemindersAsync, cancellationToken);
    }

    private async Task RunStepAsync(string step, Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try { await action(cancellationToken); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception error) { logger.LogError(error, "JobExpirationWorker step {Step} failed; independent steps will continue.", step); }
    }

    private async Task ExpireJobsAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ExpireOverdueJobsHandler>();
        var result = await handler.HandleAsync(cancellationToken);
        if (result.IsSuccess && result.Value > 0)
            logger.LogInformation("JobExpirationWorker expired {ExpiredCount} overdue OPEN job(s).", result.Value);
    }

    private async Task CompleteApplicationsAsync(CancellationToken cancellationToken)
    {
        if (!_options.Enabled) return;

        IReadOnlyList<AutoCompletionCandidateDto> candidates;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<GetAutoCompletionCandidatesHandler>();
            candidates = (await handler.HandleAsync(new(_options.BatchSize, _autoCompletionAfterId), cancellationToken)).Value;
        }

        var completed = 0;
        var skipped = 0;
        var failed = 0;
        foreach (var candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                bool changed;
                // Each command has its own DbContext/UoW, discarded even when rollback fails.
                await using (var scope = scopeFactory.CreateAsyncScope())
                {
                    var handler = scope.ServiceProvider.GetRequiredService<AutoCompleteOverdueApplicationsHandler>();
                    changed = (await handler.HandleAsync(new(candidate.ApplicationId, candidate.JobSeekerId), cancellationToken)).Value;
                }

                if (changed) completed++;
                else skipped++;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception error)
            {
                failed++;
                logger.LogError(error, "Automatic completion failed for application {ApplicationId}; later candidates will continue.", candidate.ApplicationId);
            }
            // Advance past failed candidates, so a poisoned early row cannot starve later IDs.
            // Retry them when a subsequent pass wraps to the beginning of the candidate set.
            _autoCompletionAfterId = candidate.ApplicationId;
        }
        if (candidates.Count < _options.BatchSize) _autoCompletionAfterId = 0;

        logger.LogInformation(
            "Application automatic completion pass: scanned {ScannedCount}, completed {CompletedCount}, skipped {SkippedCount}, failed {FailedCount}.",
            candidates.Count, completed, skipped, failed);
    }

    private async Task SendRemindersAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<SendPostJobReviewRemindersHandler>();
        var result = await handler.HandleAsync(cancellationToken);
        if (result.IsSuccess && result.Value > 0)
            logger.LogInformation("JobExpirationWorker queued {ReminderCount} post-job review reminder(s).", result.Value);
    }
}
