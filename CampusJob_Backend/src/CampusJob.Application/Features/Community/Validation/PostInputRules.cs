using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Community.Validation;

public static class PostInputRules
{
    public const int MaxContentLength = 20000;

    public static void ValidateContent(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new AppException(ErrorCode.CommunityContentRequired);
        }

        if (content.Length > MaxContentLength)
        {
            throw new AppException(ErrorCode.CommunityContentTooLong);
        }
    }

    public static void ValidateType(PostType? type)
    {
        if (!type.HasValue)
        {
            throw new AppException(ErrorCode.CommunityPostTypeRequired);
        }

        if (!Enum.IsDefined(type.Value))
        {
            throw new AppException(ErrorCode.CommunityPostTypeInvalid);
        }
    }
}
