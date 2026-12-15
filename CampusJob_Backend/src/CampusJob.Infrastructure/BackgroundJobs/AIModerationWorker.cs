using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Logging;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusJob.Infrastructure.BackgroundJobs;

public class AIModerationWorker : BackgroundService
{
    private readonly ILogger<AIModerationWorker> _logger;
    private readonly ISystemAudit? _audit;
    private readonly IServiceScopeFactory _scopes;
    private readonly IClock _clock;
    private const int BatchSize = 200;

    public AIModerationWorker(ILogger<AIModerationWorker> logger, IServiceScopeFactory scopes, IClock clock, ISystemAudit? audit = null)
    {
        _logger = logger;
        _scopes = scopes;
        _clock = clock;
        _audit = audit;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("AIModerationWorker started.");
        if (_audit is not null) await _audit.WriteAsync(AuditLog.Create("WORKER_STARTED", "Worker đã khởi động và đang chờ xử lý.",
            new { job = nameof(AIModerationWorker), processingImplemented = true }, metadata: new(Source: nameof(AIModerationWorker))));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ApplyDueWarningsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (DbUpdateConcurrencyException)
            {
                _logger.LogInformation("A warning changed during decay. Retrying on the next cycle.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to reduce expired moderation warnings.");
            }
            await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);
        }
    }

    public async Task ApplyDueWarningsAsync(CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        while (!cancellationToken.IsCancellationRequested)
        {
            await using var scope = _scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var users = await db.Users.AsTracking()
                .Where(u => u.NextWarningDecayAtUtc <= now)
                .OrderBy(u => u.NextWarningDecayAtUtc).ThenBy(u => u.Id)
                .Take(BatchSize).ToListAsync(cancellationToken);
            if (users.Count == 0) return;

            foreach (var user in users)
                user.ApplyWarningDecay(now);
            await db.SaveChangesAsync(cancellationToken);
            if (users.Count < BatchSize) return;
        }
    }
}
