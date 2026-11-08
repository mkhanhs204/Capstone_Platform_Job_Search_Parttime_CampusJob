using CampusJob.Application.Features.Jobs.Commands.AutoCompleteOverdueApplications;
using CampusJob.Application.Features.Jobs.Commands.ExpireOverdueJobs;
using CampusJob.Application.Features.Jobs.Commands.SendPostJobReviewReminders;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Jobs.Queries.GetAutoCompletionCandidates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Infrastructure.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

public class JobExpirationWorker : BackgroundService
{
    private static readonly TimeSpan ScanInterval = TimeSpan.FromMinutes(5);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<JobExpirationWorker> _logger;
    private readonly ApplicationAutoCompletionOptions _options;
    private readonly ISystemAudit? _audit;
    private long _autoCompletionAfterId;

    public JobExpirationWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<JobExpirationWorker> logger,
        IOptions<ApplicationAutoCompletionOptions> options,
        ISystemAudit? audit = null)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _options = options.Value;
        _audit = audit;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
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
        finally { _logger.LogInformation("JobExpirationWorker stopped."); }
    }

    // Infrastructure entry point for a single scheduled pass; never exposed as an HTTP action.
    public async Task RunOnceAsync(CancellationToken cancellationToken = default)
    {
        await AuditJob.RunAsync(_audit, nameof(JobExpirationWorker), async () =>
        {
            var expired = await RunStepAsync("job expiration", ExpireJobsAsync, cancellationToken);
            var completed = await RunStepAsync("automatic application completion", CompleteApplicationsAsync, cancellationToken);
            var reminders = await RunStepAsync("post-job review reminders", SendRemindersAsync, cancellationToken);
            return expired + completed + reminders;
        }, cancellationToken, recordEmptyRuns: false);
    }

    private async Task<int> RunStepAsync(string step, Func<CancellationToken, Task<int>> action, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try { return await action(cancellationToken); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception error)
        {
            _logger.LogError(error, "JobExpirationWorker step {Step} failed; independent steps will continue.", step);
            return 0;
        }
    }

    private async Task<int> ExpireJobsAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ExpireOverdueJobsHandler>();
        var result = await handler.HandleAsync(cancellationToken);
        if (result.IsSuccess && result.Value > 0)
        {
            _logger.LogInformation("JobExpirationWorker expired {ExpiredCount} overdue OPEN job(s).", result.Value);
            return result.Value;
        }
        return 0;
    }

    private async Task<int> CompleteApplicationsAsync(CancellationToken cancellationToken)
    {
        if (!_options.Enabled) return 0;

        IReadOnlyList<AutoCompletionCandidateDto> candidates;
        await using (var scope = _scopeFactory.CreateAsyncScope())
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
                await using (var scope = _scopeFactory.CreateAsyncScope())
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
                _logger.LogError(error, "Automatic completion failed for application {ApplicationId}; later candidates will continue.", candidate.ApplicationId);
            }
            // Advance past failed candidates, so a poisoned early row cannot starve later IDs.
            // Retry them when a subsequent pass wraps to the beginning of the candidate set.
            _autoCompletionAfterId = candidate.ApplicationId;
        }
        if (candidates.Count < _options.BatchSize) _autoCompletionAfterId = 0;

        _logger.LogInformation(
            "Application automatic completion pass: scanned {ScannedCount}, completed {CompletedCount}, skipped {SkippedCount}, failed {FailedCount}.",
            candidates.Count, completed, skipped, failed);

        return completed;
    }

    private async Task<int> SendRemindersAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<SendPostJobReviewRemindersHandler>();
        var result = await handler.HandleAsync(cancellationToken);
        if (result.IsSuccess && result.Value > 0)
        {
            _logger.LogInformation("JobExpirationWorker queued {ReminderCount} post-job review reminder(s).", result.Value);
            return result.Value;
        }
        return 0;
    }
}
