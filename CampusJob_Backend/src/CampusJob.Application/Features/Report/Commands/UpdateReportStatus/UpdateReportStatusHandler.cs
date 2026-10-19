using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;

namespace CampusJob.Application.Features.Report.Commands.UpdateReportStatus;

public sealed class UpdateReportStatusHandler(IReportRepository reports, IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(long reportId, UpdateReportStatusCommand command,
        string currentUserId, bool canManage, CancellationToken cancellationToken = default)
    {
        AuthenticationRules.RequireUser(currentUserId);
        if (!canManage)
            throw new AppException(ErrorCode.ReportForbidden);
        if (!command.Status.HasValue || !Enum.IsDefined(command.Status.Value))
            throw new AppException(ErrorCode.ReportStatusInvalid);
        var report = await reports.GetByIdAsync(reportId, cancellationToken)
            ?? throw new AppException(ErrorCode.ReportNotFound);
        report.Status = command.Status.Value;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
