using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Community;

internal static class PostRules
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
            throw new AppException(ErrorCode.CommunityContentRequired);
        }

        if (content.Length > PostValidationRules.MaxContentLength)
        {
            throw new AppException(ErrorCode.CommunityContentTooLong);
        }

        return content;
    }

    public static PostType ValidateType(PostType? type)
    {
        if (!type.HasValue)
        {
            throw new AppException(ErrorCode.CommunityPostTypeRequired);
        }

        if (!Enum.IsDefined(type.Value))
        {
            throw new AppException(ErrorCode.CommunityPostTypeInvalid);
        }

        return type.Value;
    }
}
