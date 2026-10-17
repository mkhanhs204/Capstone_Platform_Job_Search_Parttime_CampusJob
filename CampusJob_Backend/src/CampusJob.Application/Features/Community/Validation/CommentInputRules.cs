using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Community.Constants;

namespace CampusJob.Application.Features.Community.Validation;

internal static class CommentInputRules
{
    public static void ValidateContent(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new AppException(ErrorCode.CommentContentRequired);
        }

        if (content.Length > CommentConstraints.MaxContentLength)
        {
            throw new AppException(ErrorCode.CommentContentTooLong);
        }
    }
}
