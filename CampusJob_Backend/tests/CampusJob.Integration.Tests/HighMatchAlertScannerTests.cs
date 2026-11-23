using System.Text.Json;
using CampusJob.Application.Features.Matching.DTOs;
using CampusJob.Application.Features.Notifications;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Integrations.Firebase;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CampusJob.Integration.Tests;

public class HighMatchAlertScannerTests
{
    [Fact]
    public void BuildAlertContent_SingleJob_ProducesSingleModeAndJobDetailTargetUrl()
    {
        var job = new MatchingJobDto(
            JobId: 42,
            Title: "Nhân viên pha chế Part-time",
            CompanyName: "The Coffee House",
            Category: "F&B",
            SalaryPerHour: 32000,
            DistanceKm: 1.4,
            MatchScore: 91.6);

        var (title, content, payloadJson) = HighMatchAlertScannerWorker.BuildAlertContent([job], 80);

        Assert.Contains("92%", title);
        Assert.Contains("Nhân viên pha chế Part-time", title);
        Assert.Contains("The Coffee House", content);
        Assert.Contains("1.4 km", content);

        using var doc = JsonDocument.Parse(payloadJson);
        Assert.Equal(HighMatchAlertConstants.AlertModeSingle, doc.RootElement.GetProperty("alertMode").GetString());
        Assert.Equal(42, doc.RootElement.GetProperty("jobId").GetInt64());
        Assert.Equal("#/job/42", doc.RootElement.GetProperty("targetUrl").GetString());
    }

    [Fact]
    public void BuildAlertContent_MultipleJobs_ProducesDigestModeAndFilteredJobsTargetUrl()
    {
        var jobs = new List<MatchingJobDto>
        {
            new(101, "Pha chế ca tối", "Highlands", "F&B", 30000, 1.2, 91.0),
            new(105, "Gia sư Toán", "Trung tâm A", "Giáo dục", 80000, 2.0, 86.2),
            new(112, "Bán hàng cuối tuần", "Shop X", "Bán lẻ", 28000, 2.5, 83.4)
        };

        var (title, content, payloadJson) = HighMatchAlertScannerWorker.BuildAlertContent(jobs, 80);

        Assert.Equal("Có 3 việc làm mới phù hợp > 80%", title);
        Assert.Contains("Pha chế ca tối (91%)", content);
        Assert.Contains("Gia sư Toán (86%)", content);
        Assert.Contains("và 1 việc khác", content);

        using var doc = JsonDocument.Parse(payloadJson);
        Assert.Equal(HighMatchAlertConstants.AlertModeDigest, doc.RootElement.GetProperty("alertMode").GetString());
        Assert.Equal(80, doc.RootElement.GetProperty("minScore").GetInt32());
        Assert.Equal("#/jobs?tab=matching&minScore=80&alertJobs=101,105,112", doc.RootElement.GetProperty("targetUrl").GetString());
    }

    [Fact]
    public async Task FirebasePushSender_GracefullySkipsWhenCredentialsMissing()
    {
        var sender = new FirebasePushSender(
            Options.Create(new FirebaseOptions
            {
                Enabled = true,
                CredentialsPath = ".local/non-existent-firebase-test-key.json"
            }),
            NullLogger<FirebasePushSender>.Instance);

        var result = await sender.SendMulticastAsync(["dummy-token-1"], "Test", "Body");

        Assert.True(result.SkippedNotConfigured);
        Assert.Equal(0, result.FailureCount);
        Assert.Empty(result.InvalidTokens);
    }
}
