using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;

public sealed class AnalyzeContentCommandValidator
{
    public const int MaxTextLength = 20_000;

    public (string ContentType, string Text) Validate(AnalyzeContentCommand command)
    {
        if (command is null)
            throw new AppException(ErrorCode.AiModerationInputRequired);

        var contentType = command.ContentType?.Trim().ToUpperInvariant();
        if (contentType is not ("JOB" or "POST" or "COMMENT" or "REVIEW"))
            throw new AppException(ErrorCode.AiModerationContentTypeInvalid);

        if (string.IsNullOrWhiteSpace(command.Text))
            throw new AppException(ErrorCode.AiModerationTextRequired);

        if (command.Text.Length > MaxTextLength)
            throw new AppException(ErrorCode.AiModerationTextTooLong);

        return (contentType, command.Text);
    }
}
