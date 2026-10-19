using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using CampusJob.Application.Features.Report.DTOs;

namespace CampusJob.Application.Features.Report.Queries.GetReportDetail;

public sealed class GetReportDetailHandler(IReportRepository reports)
{
    public async Task<Result<ReportDto>> HandleAsync(long reportId, string currentUserId,
        bool canManage, CancellationToken cancellationToken = default)
    {
        AuthenticationRules.RequireUser(currentUserId);
        var report = await reports.GetByIdAsync(reportId, cancellationToken)
            ?? throw new AppException(ErrorCode.ReportNotFound);
        if (!canManage && report.ReporterId != currentUserId)
            throw new AppException(ErrorCode.ReportForbidden);
        return Result<ReportDto>.Success(new()
        {
            Id = report.Id, ReporterId = report.ReporterId, TargetType = report.TargetType,
            TargetId = report.TargetId, Reason = report.Reason, Status = report.Status,
            CreatedAtUtc = report.CreatedAtUtc
        });
    }
}
