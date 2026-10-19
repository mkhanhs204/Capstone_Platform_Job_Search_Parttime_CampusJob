using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Community.Validation;

internal static class CommentInputRules
{
    public static void ValidateContent(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new AppException(ErrorCode.CommentContentRequired);
        }

        if (content.Length > 200)
        {
            throw new AppException(ErrorCode.CommentContentTooLong);
        }
    }
}
