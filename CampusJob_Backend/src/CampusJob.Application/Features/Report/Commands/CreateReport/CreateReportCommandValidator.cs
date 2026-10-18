using System.Globalization;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Report.Commands.CreateReport;

public sealed class CreateReportCommandValidator
{
    public (ReportTargetType Type, string TargetId, string Reason) Validate(CreateReportCommand command)
    {
        if (!command.TargetType.HasValue || !Enum.IsDefined(command.TargetType.Value))
            throw new AppException(ErrorCode.ReportTargetTypeInvalid);
        if (string.IsNullOrWhiteSpace(command.TargetId))
            throw new AppException(ErrorCode.ReportTargetIdInvalid);

        var targetId = command.TargetId.Trim();
        if (targetId.Length > 50)
            throw new AppException(ErrorCode.ReportTargetIdInvalid);
        if (command.TargetType.Value != ReportTargetType.User)
        {
            if (!long.TryParse(targetId, NumberStyles.None, CultureInfo.InvariantCulture, out var numericId) || numericId <= 0)
                throw new AppException(ErrorCode.ReportTargetIdInvalid);
            targetId = numericId.ToString(CultureInfo.InvariantCulture);
        }

        if (string.IsNullOrWhiteSpace(command.Reason))
            throw new AppException(ErrorCode.ReportReasonRequired);
        var reason = command.Reason.Trim();
        if (reason.Length > 1000)
            throw new AppException(ErrorCode.ReportReasonTooLong);
        return (command.TargetType.Value, targetId, reason);
    }
}
