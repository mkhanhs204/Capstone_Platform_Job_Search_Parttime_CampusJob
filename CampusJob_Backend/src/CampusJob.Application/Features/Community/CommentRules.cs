using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Community;

internal static class CommentRules
{
    public static void RequireUser(string? currentUserId)
    {
        if (string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new AppException(ErrorCode.AuthenticationRequired);
        }
    }

    public static string ValidateContent(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new AppException(ErrorCode.CommentContentRequired);
        }

        if (content.Length > PostValidationRules.MaxCommentContentLength)
        {
            throw new AppException(ErrorCode.CommentContentTooLong);
        }

        return content;
    }
}