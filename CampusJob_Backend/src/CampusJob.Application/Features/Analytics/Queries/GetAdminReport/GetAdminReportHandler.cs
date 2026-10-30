using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Analytics.DTOs;
using CampusJob.Application.Features.SystemLog.Query.GetSystemLogReport;

namespace CampusJob.Application.Features.Analytics.Queries.GetAdminReport;

public sealed class GetAdminReportHandler(AnalyticsAccessGuard access, GetSystemLogReportValidator validator,
    IAnalyticsRepository repository, IClock clock)
{
    public async Task<Result<AdminReportDto>> HandleAsync(GetAdminReportQuery query, CancellationToken cancellationToken = default)
    {
        await access.RequireAccessAsync(adminOnly: true, cancellationToken: cancellationToken);
        var dates = validator.Validate(new GetSystemLogReportQuery { FromDate = query.FromDate, ToDate = query.ToDate });
        return Result<AdminReportDto>.Success(await repository.GetAdminReportAsync(new(dates.FromDate, dates.ToDate), clock.UtcNow, cancellationToken));
    }
}
