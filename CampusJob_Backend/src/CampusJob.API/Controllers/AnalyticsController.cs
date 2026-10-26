using CampusJob.API.Services;
using CampusJob.API.Filters;
using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Application.Features.Analytics.Queries.GetAnalyticsOverview;
using CampusJob.Application.Features.Analytics.Queries.GetJobPostingPerformance;
using CampusJob.Application.Features.Analytics.Queries.GetOperationalStatistics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/analytics")]
[Authorize(Policy = "ManagerOrAdmin")]
[AnalyticsQueryValidation]
public sealed class AnalyticsController(GetOperationalStatisticsHandler operationalStatistics,
    GetJobPostingPerformanceHandler jobPostingPerformance, GetAnalyticsOverviewHandler overview) : ControllerBase
{
    [HttpGet("overview")]
    public async Task<ActionResult<AnalyticsOverviewDto>> GetOverview(
        [FromQuery] GetAnalyticsOverviewQuery query, CancellationToken cancellationToken) =>
        Ok((await overview.HandleAsync(query, cancellationToken)).Value);

    [HttpGet("operational-statistics")]
    public async Task<ActionResult<OperationalStatisticsDto>> GetOperationalStatistics(
        [FromQuery] GetOperationalStatisticsQuery query, CancellationToken cancellationToken) =>
        Ok((await operationalStatistics.HandleAsync(query, cancellationToken)).Value);

    [HttpGet("job-posting-performance")]
    public async Task<ActionResult<JobPostingPerformanceDto>> GetJobPostingPerformance(
        [FromQuery] GetJobPostingPerformanceQuery query, CancellationToken cancellationToken) =>
        Ok((await jobPostingPerformance.HandleAsync(query, cancellationToken)).Value);

    [HttpGet("operational-statistics/export")]
    public async Task<IActionResult> ExportOperationalStatistics(
        [FromQuery] GetOperationalStatisticsQuery query, CancellationToken cancellationToken)
    {
        var result = (await operationalStatistics.HandleAsync(query, cancellationToken)).Value;
        return File(AnalyticsCsvWriter.OperationalStatistics(result), "text/csv; charset=utf-8",
            $"operational-statistics-{result.Period.FromDate:yyyyMMdd}-{result.Period.ToDate:yyyyMMdd}.csv");
    }

    [HttpGet("job-posting-performance/export")]
    public async Task<IActionResult> ExportJobPostingPerformance(
        [FromQuery] GetJobPostingPerformanceQuery query, CancellationToken cancellationToken)
    {
        var result = (await jobPostingPerformance.ExportAsync(query, cancellationToken)).Value;
        return File(AnalyticsCsvWriter.JobPostingPerformance(result), "text/csv; charset=utf-8",
            $"job-posting-performance-{result.Period.FromDate:yyyyMMdd}-{result.Period.ToDate:yyyyMMdd}.csv");
    }
}
