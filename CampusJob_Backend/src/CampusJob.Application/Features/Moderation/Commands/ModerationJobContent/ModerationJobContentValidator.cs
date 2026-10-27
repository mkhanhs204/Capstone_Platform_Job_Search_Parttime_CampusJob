using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Moderation.Commands.ModerationJobContent;

public sealed class ModerationJobContentValidator
{
    public (ModerationActionAction Action, Guid ExpectedVersion) Validate(ModerationJobContentCommand command)
    {
        var action = command.Action
            ?? throw new AppException(ErrorCode.ModerationActionInvalid);
        if (action is not (ModerationActionAction.Approve or ModerationActionAction.Reject))
            throw new AppException(ErrorCode.ModerationActionInvalid);

        var expectedVersion = command.ExpectedVersion
            ?? throw new AppException(ErrorCode.ModerationVersionRequired);

        if (action == ModerationActionAction.Reject && string.IsNullOrWhiteSpace(command.Reason))
            throw new AppException(ErrorCode.ModerationReasonRequired);

        return (action, expectedVersion);
    }
}
