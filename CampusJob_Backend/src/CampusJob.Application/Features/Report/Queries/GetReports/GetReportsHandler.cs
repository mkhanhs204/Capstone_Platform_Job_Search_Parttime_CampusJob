using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using CampusJob.Application.Features.Report.DTOs;

namespace CampusJob.Application.Features.Report.Queries.GetReports;

public sealed class GetReportsHandler(IReportRepository reports, GetReportsValidator validator)
{
    public async Task<Result<ReportsResponseDto>> HandleAsync(GetReportsQuery query,
        string currentUserId, bool canManage, bool mine = false, CancellationToken cancellationToken = default)
    {
        AuthenticationRules.RequireUser(currentUserId);
        if (!mine && !canManage)
            throw new AppException(ErrorCode.ReportForbidden);
        validator.Validate(query);

        var rows = await reports.GetReportsAsync(query.AfterId, query.Limit + 1, query,
            mine ? currentUserId : query.ReporterId?.Trim(), cancellationToken);
        var items = rows.Take(query.Limit).ToList();
        var hasMore = rows.Count > query.Limit;
        return Result<ReportsResponseDto>.Success(new()
        {
            Items = items, HasMore = hasMore, NextAfterId = hasMore ? items.Last().Id : null
        });
    }
}
