namespace CampusJob.Application.Common.Exceptions;

public sealed class ErrorCode
{
    public int Code { get; }
    public string Message { get; }
    public ErrorType Type { get; }

    private ErrorCode(int code, string message, ErrorType type)
    {
        Code = code;
        Message = message;
        Type = type;
    }

    public static readonly ErrorCode AuthenticationRequired =
        new(1001, "Authentication is required to access this resource.", ErrorType.Unauthenticated);

    public static readonly ErrorCode InvalidCredentials =
        new(1002, "The email or password is incorrect.", ErrorType.Unauthenticated);

    public static readonly ErrorCode InvalidToken =
        new(1003, "The authentication token is invalid.", ErrorType.Unauthenticated);

    public static readonly ErrorCode TokenExpired =
        new(1004, "The authentication token has expired. Please sign in again.", ErrorType.Unauthenticated);

    public static readonly ErrorCode CommunityPostNotFound =
        new(6004, "The post was not found.", ErrorType.NotFound);

    public static readonly ErrorCode PostForbidden =
        new(6015, "You do not have permission to modify this post.", ErrorType.Forbidden);

    public static readonly ErrorCode CommunityInvalidLimit =
        new(6009, "Limit must be between 1 and 50.", ErrorType.Validation);

    public static readonly ErrorCode CommunityTitleTooLong =
        new(6010, "The title must not exceed 50 characters.", ErrorType.Validation);

    public static readonly ErrorCode CommunityContentRequired =
        new(6011, "Post content is required and must not be blank.", ErrorType.Validation);

    public static readonly ErrorCode CommunityContentTooLong =
        new(6012, "Post content must not exceed 1000 characters.",
            ErrorType.Validation);

    public static readonly ErrorCode CommunityPostTypeRequired =
        new(6013, "Post type is required.", ErrorType.Validation);

    public static readonly ErrorCode CommunityPostTypeInvalid =
        new(6014, "Post type must be Experience, Tip, or Warning.", ErrorType.Validation);
    public static readonly ErrorCode CommentContentRequired =
        new(6020, "Comment content is required and must not be blank.", ErrorType.Validation);

    public static readonly ErrorCode CommentContentTooLong =
        new(6021, "Comment content must not exceed 200 characters.",
            ErrorType.Validation);

    public static readonly ErrorCode CommentNotFound =
        new(6022, "The comment was not found.", ErrorType.NotFound);

    public static readonly ErrorCode CommentForbidden =
        new(6023, "You do not have permission to modify this comment.", ErrorType.Forbidden);

    public static readonly ErrorCode PostIsHidden =
        new(6015, "Post is hidden.", ErrorType.Validation);

    public static readonly ErrorCode ReportTargetTypeInvalid =
        new(7001, "A valid report target type is required.", ErrorType.Validation);
    public static readonly ErrorCode ReportTargetIdInvalid =
        new(7002, "A valid target ID of at most 50 characters is required.", ErrorType.Validation);
    public static readonly ErrorCode ReportReasonRequired =
        new(7003, "A report reason is required and must not be blank.", ErrorType.Validation);
    public static readonly ErrorCode ReportReasonTooLong =
        new(7004, "The report reason must not exceed 1000 characters.", ErrorType.Validation);
    public static readonly ErrorCode ReportTargetNotFound =
        new(7005, "The reported target was not found.", ErrorType.NotFound);
    public static readonly ErrorCode ReportNotFound =
        new(7006, "The report was not found.", ErrorType.NotFound);
    public static readonly ErrorCode ReportForbidden =
        new(7007, "You do not have permission to access or manage this report.", ErrorType.Forbidden);
    public static readonly ErrorCode ReportStatusInvalid =
        new(7008, "A valid report status is required.", ErrorType.Validation);
    public static readonly ErrorCode ReportPaginationInvalid =
        new(7009, "Limit must be between 1 and 50, and afterId must be positive.", ErrorType.Validation);
    public static readonly ErrorCode ModerationActionInvalid =
        new(7010, "The moderation action is not supported for this target.", ErrorType.Validation);
    public static readonly ErrorCode ModerationStatusInvalid =
        new(7011, "The requested status is invalid for this moderation action.", ErrorType.Validation);
}
