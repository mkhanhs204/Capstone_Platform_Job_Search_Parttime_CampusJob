using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Report.Commands.UpdateReportStatus;

public sealed class UpdateReportStatusValidator
{
    public ReportStatus Validate(UpdateReportStatusCommand command)
    {
        if (command.Status is not ReportStatus status || !Enum.IsDefined(status))
            throw new AppException(ErrorCode.ReportStatusInvalid);

        return status;
    }
}
