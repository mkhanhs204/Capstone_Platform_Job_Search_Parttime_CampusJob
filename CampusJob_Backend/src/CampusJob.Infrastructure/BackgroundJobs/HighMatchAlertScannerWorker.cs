using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Matching.DTOs;
using CampusJob.Application.Features.Matching.Queries.GetMatchingJobs;
using CampusJob.Application.Features.Matching.Services;
using CampusJob.Application.Features.Notifications;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.BackgroundJobs;

/// <summary>
/// Background worker quét định kỳ các việc làm Active mới phù hợp cao cho từng JobSeeker đã bật cảnh báo,
/// gộp thông minh (1 việc -> mở Job Detail, >= 2 việc -> Digest mở danh sách lọc > minScore),
/// lưu chống trùng theo từng cặp (JobSeekerId, JobId) trong DB và đẩy qua NotificationOutbox (SignalR + FCM Push).
/// </summary>
public class HighMatchAlertScannerWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<HighMatchAlertScannerWorker> _logger;
    private readonly HighMatchAlertOptions _options;
    private readonly IClock? _clock;
    private int _running;

    public HighMatchAlertScannerWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<HighMatchAlertScannerWorker> logger,
        IOptions<HighMatchAlertOptions>? options = null,
        IClock? clock = null)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _options = options?.Value ?? new HighMatchAlertOptions();
        _clock = clock;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalSeconds = Math.Clamp(_options.ScanIntervalSeconds, 10, 3600);
        _logger.LogInformation(
            "HighMatchAlertScannerWorker started. Enabled: {Enabled}; IntervalSeconds: {Interval}; LookbackHours: {LookbackHours}.",
            _options.Enabled, intervalSeconds, _options.LookbackHours);

        // Chờ ngắn sau khi startup để tránh tranh chấp tài nguyên lúc API mới khởi động
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(Math.Min(15, intervalSeconds)), stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "HighMatchAlertScannerWorker encountered an error during scan pass.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(intervalSeconds), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _logger.LogInformation("HighMatchAlertScannerWorker stopped.");
    }

    /// <summary>
    /// Thực thi 1 chu kỳ quét. Trả về số lượng thông báo (đơn hoặc gộp) đã được tạo vào Notification + Outbox.
    /// </summary>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_options.Enabled || Interlocked.CompareExchange(ref _running, 1, 0) != 0)
            return 0;

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<CampusJobDbContext>();
            var matchingCoordinator = scope.ServiceProvider.GetRequiredService<IMatchingCoordinator>();
            var outboxRepository = scope.ServiceProvider.GetRequiredService<INotificationOutboxRepository>();

            var nowUtc = _clock?.UtcNow ?? DateTime.UtcNow;
            var lookbackHours = Math.Clamp(_options.LookbackHours, 1, 720);
            var cutoffUtc = nowUtc.AddHours(-lookbackHours);

            // 1. Kiểm tra nhanh các việc làm Open mới trong cửa sổ lookback
            var recentActiveJobIds = await dbContext.Jobs
                .AsNoTracking()
                .Where(j => j.Status == JobStatus.Open
                    && !j.IsHidden
                    && j.CreatedAtUtc >= cutoffUtc
                    && (!j.Deadline.HasValue || j.Deadline.Value > nowUtc))
                .Select(j => j.Id)
                .ToListAsync(cancellationToken);

            if (recentActiveJobIds.Count == 0)
                return 0;

            var recentActiveJobIdSet = recentActiveJobIds.ToHashSet();

            // 2. Lấy danh sách JobSeeker đang bật nút gạt cảnh báo và tài khoản Active
            var optedInRows = await dbContext.JobSeekerPreferences
                .AsNoTracking()
                .Where(p => p.HighMatchAlertEnabled
                    && p.JobSeeker.User.AccountStatus == AccountStatus.Active)
                .OrderBy(p => p.JobSeekerId)
                .Select(p => new
                {
                    p.JobSeekerId,
                    p.HighMatchAlertThreshold
                })
                .ToListAsync(cancellationToken);

            var optedInSeekers = optedInRows
                .Select(p => new OptedInSeeker(
                    p.JobSeekerId,
                    p.HighMatchAlertThreshold > 0 ? p.HighMatchAlertThreshold : 80))
                .ToList();

            if (optedInSeekers.Count == 0)
                return 0;

            var alertsCreated = 0;
            var maxJobsPerDigest = Math.Clamp(_options.MaxJobsPerDigest, 1, 30);
            var candidateLimit = Math.Clamp(_options.MatchingCandidateLimit, 10, 100);

            foreach (var seeker in optedInSeekers)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    var created = await ProcessSeekerAsync(
                        dbContext,
                        matchingCoordinator,
                        outboxRepository,
                        seeker,
                        recentActiveJobIdSet,
                        candidateLimit,
                        maxJobsPerDigest,
                        nowUtc,
                        cancellationToken);

                    if (created)
                        alertsCreated++;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Failed to evaluate high-match alerts for JobSeeker {JobSeekerId}.",
                        seeker.JobSeekerId);
                }
            }

            if (alertsCreated > 0)
            {
                _logger.LogInformation(
                    "HighMatchAlertScannerWorker completed pass: created {AlertCount} alert notifications across {SeekerCount} opted-in seekers.",
                    alertsCreated, optedInSeekers.Count);
            }

            return alertsCreated;
        }
        finally
        {
            Volatile.Write(ref _running, 0);
        }
    }

    private async Task<bool> ProcessSeekerAsync(
        CampusJobDbContext dbContext,
        IMatchingCoordinator matchingCoordinator,
        INotificationOutboxRepository outboxRepository,
        OptedInSeeker seeker,
        HashSet<long> recentActiveJobIdSet,
        int candidateLimit,
        int maxJobsPerDigest,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var recommendations = await matchingCoordinator.GetRecommendationsAsync(
            new GetMatchingJobsQuery(JobSeekerId: seeker.JobSeekerId, Limit: candidateLimit),
            cancellationToken);

        if (recommendations.Count == 0)
            return false;

        // Lọc các job mới (trong lookback) có MatchScore > ngưỡng người dùng cấu hình (VD: > 80%)
        var qualifying = recommendations
            .Where(j => recentActiveJobIdSet.Contains(j.JobId) && j.MatchScore > seeker.Threshold)
            .OrderByDescending(j => j.MatchScore)
            .ThenByDescending(j => j.JobId)
            .ToList();

        if (qualifying.Count == 0)
            return false;

        var candidateIds = qualifying.Select(j => j.JobId).ToList();
        var alreadyAlertedIds = (await dbContext.HighMatchAlertDeliveries
            .AsNoTracking()
            .Where(d => d.JobSeekerId == seeker.JobSeekerId && candidateIds.Contains(d.JobId))
            .Select(d => d.JobId)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        var freshJobs = qualifying
            .Where(j => !alreadyAlertedIds.Contains(j.JobId))
            .Take(maxJobsPerDigest)
            .ToList();

        if (freshJobs.Count == 0)
            return false;

        var (title, content, payloadJson) = BuildAlertContent(freshJobs, seeker.Threshold);
        var eventKey = BuildDeterministicEventKey(seeker.JobSeekerId, freshJobs.Select(j => j.JobId));

        var notification = new Notification
        {
            UserId = seeker.JobSeekerId,
            NotificationType = HighMatchAlertConstants.NotificationType,
            Title = title,
            Content = content,
            Payload = payloadJson,
            IsRead = false,
            CreatedAtUtc = nowUtc
        };

        var outbox = new NotificationOutbox
        {
            EventKey = eventKey,
            EventType = HighMatchAlertConstants.EventType,
            RecipientUserId = seeker.JobSeekerId,
            Payload = payloadJson,
            DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
            CreatedAtUtc = nowUtc
        };

        var added = await outboxRepository.AddAsync(notification, outbox, cancellationToken);
        if (!added)
            return false;

        // Lưu Notification + Outbox trước để có Notification.Id cho bảng audit/dedup deliveries
        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var job in freshJobs)
        {
            dbContext.HighMatchAlertDeliveries.Add(new HighMatchAlertDelivery
            {
                JobSeekerId = seeker.JobSeekerId,
                JobId = job.JobId,
                MatchScore = Math.Round((decimal)job.MatchScore, 2),
                NotificationId = notification.Id,
                AlertedAtUtc = nowUtc
            });
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    internal static (string Title, string Content, string PayloadJson) BuildAlertContent(
        IReadOnlyList<MatchingJobDto> jobs,
        int threshold)
    {
        if (jobs.Count == 1)
        {
            var top = jobs[0];
            var roundedScore = (int)Math.Round(top.MatchScore, MidpointRounding.AwayFromZero);
            var title = Truncate($"Việc làm phù hợp {roundedScore}%: {top.Title}", 255);
            var salaryText = FormatSalary(top);
            var locationText = top.IsRemote
                ? "Làm từ xa"
                : (top.Explanation?.IsDistanceApplicable ?? true)
                    ? $"Cách {top.DistanceKm.ToString("0.0", CultureInfo.InvariantCulture)} km"
                    : (!string.IsNullOrWhiteSpace(top.Address) ? top.Address : "Chưa rõ khoảng cách");
            var content = $"{top.CompanyName} • {salaryText} • {locationText}";
            var targetUrl = $"/job/{top.JobId}";

            var payloadJson = JsonSerializer.Serialize(new
            {
                alertMode = HighMatchAlertConstants.AlertModeSingle,
                jobId = top.JobId,
                jobIds = new[] { top.JobId },
                minScore = threshold,
                matchScore = roundedScore,
                count = 1,
                targetUrl
            });

            return (title, content, payloadJson);
        }

        var jobIds = jobs.Select(j => j.JobId).ToArray();
        var topScore = (int)Math.Round(jobs[0].MatchScore, MidpointRounding.AwayFromZero);
        var digestTitle = Truncate($"Có {jobs.Count} việc làm mới phù hợp > {threshold}%", 255);

        var previewItems = jobs.Take(2)
            .Select(j => $"{j.Title} ({(int)Math.Round(j.MatchScore, MidpointRounding.AwayFromZero)}%)")
            .ToList();
        var digestContent = jobs.Count > 2
            ? $"Nổi bật: {string.Join(", ", previewItems)} và {jobs.Count - 2} việc khác. Chạm để xem danh sách."
            : $"Nổi bật: {string.Join(", ", previewItems)}. Chạm để xem danh sách.";

        var digestTargetUrl = $"/jobs?tab=matching&minScore={threshold}&alertJobs={string.Join(",", jobIds)}";
        var digestPayloadJson = JsonSerializer.Serialize(new
        {
            alertMode = HighMatchAlertConstants.AlertModeDigest,
            jobId = jobs[0].JobId,
            jobIds,
            minScore = threshold,
            matchScore = topScore,
            count = jobs.Count,
            targetUrl = digestTargetUrl
        });

        return (digestTitle, digestContent, digestPayloadJson);
    }

    private static string BuildDeterministicEventKey(string seekerId, IEnumerable<long> jobIds)
    {
        var sorted = string.Join(",", jobIds.OrderBy(id => id));
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{seekerId}|{sorted}"));
        var shortHash = Convert.ToHexString(hashBytes)[..24].ToLowerInvariant();
        return $"high-match:{seekerId}:{shortHash}";
    }

    private static string FormatSalary(MatchingJobDto job)
    {
        if (!string.IsNullOrWhiteSpace(job.SalaryDisplay))
            return job.SalaryDisplay;

        if (job.SalaryPerHour > 0)
            return $"{job.SalaryPerHour:N0}đ/giờ";

        return "Thỏa thuận";
    }

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..(maxLength - 1)] + "…";

    private sealed record OptedInSeeker(string JobSeekerId, int Threshold);
}
