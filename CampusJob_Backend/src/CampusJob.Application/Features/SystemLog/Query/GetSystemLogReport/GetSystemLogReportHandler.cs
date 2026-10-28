using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Analytics;
using CampusJob.Application.Features.SystemLog.DTOs;

namespace CampusJob.Application.Features.SystemLog.Query.GetSystemLogReport;

public sealed class GetSystemLogReportHandler(
    AnalyticsAccessGuard access,
    GetSystemLogReportValidator validator,
    ISystemLogRepository repository,
    IClock clock)
{
    public async Task<Result<SystemLogReportDto>> HandleAsync(
        GetSystemLogReportQuery query,
        CancellationToken cancellationToken = default)
    {
        await access.RequireAccessAsync(
            adminOnly: true,
            cancellationToken: cancellationToken);

        var period = validator.Validate(query);
        var report = await repository.GetSystemLogReportAsync(
            VietnamAnalyticsCalendar.StartUtc(period.FromDate),
            VietnamAnalyticsCalendar.StartUtc(period.ToDate.AddDays(1)),
            cancellationToken);

        report.FromDate = period.FromDate;
        report.ToDate = period.ToDate;
        report.GeneratedAtUtc = clock.UtcNow;
        var dailyCounts = report.DailyTrend.ToDictionary(row => row.Date, row => row.Count);
        report.DailyTrend = Enumerable.Range(0, period.ToDate.DayNumber - period.FromDate.DayNumber + 1)
            .Select(offset => period.FromDate.AddDays(offset))
            .Select(date => new SystemLogDailyReportDto(date, dailyCounts.GetValueOrDefault(date)))
            .ToList();
        return Result<SystemLogReportDto>.Success(report);
    }
}
