using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Report.Commands.CreationModerationAction;

public sealed class CreateModerationActionValidate
{
    public void Validate(CreateModerationActionCommand command)
    {
        if (!Enum.IsDefined(command.Action))
            throw new AppException(ErrorCode.ModerationActionInvalid);
    }

    public void ValidateNewStatus(string? requestedStatus, string expectedStatus)
    {
        if (!string.IsNullOrWhiteSpace(requestedStatus) && !StatusEquals(requestedStatus, expectedStatus))
            throw new AppException(ErrorCode.ModerationStatusInvalid);
    }

    public AccountStatus ParseAccountStatus(string? requestedStatus)
    {
        if (!string.IsNullOrWhiteSpace(requestedStatus))
        {
            foreach (var status in Enum.GetValues<AccountStatus>())
            {
                if (StatusEquals(requestedStatus, status.ToString()))
                    return status;
            }
        }

        throw new AppException(ErrorCode.ModerationStatusInvalid);
    }

    private static bool StatusEquals(string left, string right) =>
        string.Equals(left.Trim().Replace("_", ""), right.Replace("_", ""), StringComparison.OrdinalIgnoreCase);
}
