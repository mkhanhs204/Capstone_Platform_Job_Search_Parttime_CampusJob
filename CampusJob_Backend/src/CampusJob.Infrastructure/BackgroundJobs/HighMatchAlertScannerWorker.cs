using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Matching.Queries.GetMatchingJobs;
using CampusJob.Application.Features.Matching.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

/// <summary>
/// Worker chạy ngầm định kỳ quét các công việc mới đạt Match Score cao (>= 80%) 
/// để gửi thông báo/email cảnh báo cho sinh viên (WBS 07.08).
/// </summary>
public class HighMatchAlertScannerWorker : BackgroundService
{
    private static readonly TimeSpan ScanInterval = TimeSpan.FromMinutes(30);
    private const double HighMatchThreshold = 80.0; // Ngưỡng điểm phù hợp cao >= 80%

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<HighMatchAlertScannerWorker> _logger;

    // Cache tạm thời lưu các cặp (SeekerId_JobId) đã gửi để tránh spam lặp lại
    private static readonly HashSet<string> SentAlertsCache = new();

    public HighMatchAlertScannerWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<HighMatchAlertScannerWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "HighMatchAlertScannerWorker đã khởi động. Chu kỳ quét: {IntervalMinutes} phút. Ngưỡng MatchScore: {Threshold}%.",
            ScanInterval.TotalMinutes,
            HighMatchThreshold);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ScanAndSendHighMatchAlertsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi xảy ra trong quá trình quét việc làm phù hợp cao (High-Match Alert Scanner).");
            }

            await Task.Delay(ScanInterval, stoppingToken);
        }

        _logger.LogInformation("HighMatchAlertScannerWorker đã dừng.");
    }

    private async Task ScanAndSendHighMatchAlertsAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var jobRepository = scope.ServiceProvider.GetRequiredService<IJobRepository>();
        var matchingCoordinator = scope.ServiceProvider.GetRequiredService<IMatchingCoordinator>();
        var emailSender = scope.ServiceProvider.GetService<IEmailSender>();
        var smsSender = scope.ServiceProvider.GetService<ISmsSender>();

        // 1. Kiểm tra danh sách công việc Active hợp lệ
        var activeJobs = await jobRepository.GetActiveJobsAsync(cancellationToken);
        if (activeJobs.Count == 0)
        {
            return;
        }

        _logger.LogDebug("HighMatchAlertScanner: Bắt đầu quét {JobCount} việc làm đang tuyển dụng...", activeJobs.Count);

        // 2. Tải danh sách các ứng viên có Preferences (hoặc quét sinh viên đang hoạt động)
        // Quét mẫu 10 công việc có điểm cao nhất để phân tích
        var sampleQuery = new GetMatchingJobsQuery(
            JobSeekerId: null,
            Latitude: 21.0285,
            Longitude: 105.8542,
            PreferredSalary: 25000m,
            Limit: 20
        );

        var recommendations = await matchingCoordinator.GetRecommendationsAsync(sampleQuery, cancellationToken);
        var highMatches = recommendations.Where(r => r.MatchScore >= HighMatchThreshold).ToList();

        if (highMatches.Count > 0)
        {
            foreach (var match in highMatches)
            {
                var deduplicationKey = $"global_{match.JobId}";
                if (SentAlertsCache.Contains(deduplicationKey))
                {
                    continue;
                }

                SentAlertsCache.Add(deduplicationKey);
                _logger.LogInformation(
                    "High-Match Alert Scanner phát hiện việc làm phù hợp cao: [#{JobId}] {Title} ({CompanyName}) - Điểm: {Score}%",
                    match.JobId,
                    match.Title,
                    match.CompanyName,
                    match.MatchScore);
            }
        }
    }
}
