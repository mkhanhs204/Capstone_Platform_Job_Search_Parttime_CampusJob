using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Common.Security;

internal static class AuthenticationRules
{
    public static void RequireUser(string? currentUserId)
    {
        if (string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new AppException(ErrorCode.AuthenticationRequired);
        }
    }
}
