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
        new(1002, "Incorrect email or password. Please check again.", ErrorType.Unauthenticated);

    public static readonly ErrorCode InvalidToken =
        new(1003, "The authentication token is invalid.", ErrorType.Unauthenticated);

    public static readonly ErrorCode TokenExpired =
        new(1004, "Your session has expired. Please sign in again to continue.", ErrorType.Unauthenticated);

    public static readonly ErrorCode AccountNotVerified =
        new(1005, "Your account is not activated. Please check your email to verify your account.", ErrorType.Unauthenticated);

    public static readonly ErrorCode AccountBlockedOrInactive =
        new(1006, "Your account has been blocked or deactivated due to policy violations. Please contact support for assistance.", ErrorType.Forbidden);

    public static readonly ErrorCode EmailAlreadyExists =
        new(1007, "An account with this email address already exists.", ErrorType.Conflict);

    public static readonly ErrorCode UsernameAlreadyExists =
        new(1008, "This username is already taken", ErrorType.Conflict);

    public static readonly ErrorCode InvalidOrExpireOtp =
        new(1009, "The verification code (OTP) is invalid or has expired.", ErrorType.Validation);

    public static readonly ErrorCode OtpRateLimitExceeded =
        new(1010, "Please wait at least 60 seconds before requesting a new OTP or try again later.", ErrorType.Validation);

    public static readonly ErrorCode InvalidRegistrationRole =
        new(1011, "Public registration only allows JOBSEEKER or RECRUITER roles.", ErrorType.Validation);

    public static readonly ErrorCode CurrentPasswordIncorrect =
        new(1012, "Current password is incorrect.", ErrorType.Validation);

    public static readonly ErrorCode NewPasswordMustDiffer =
        new(1013, "The new password must be different from your current password.", ErrorType.Validation);

    public static readonly ErrorCode LoginRateLimitExceeded =
        new(1014, "Too many failed login attempts. Please try again in 15 minutes.", ErrorType.Forbidden);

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

    public static readonly ErrorCode CommunityHiddenPostsForbidden =
        new(6024, "Only managers and admins can view hidden community posts.", ErrorType.Forbidden);
    public static readonly ErrorCode CommunityFilterInvalid =
        new(6025, "Search must not exceed 200 characters, author ID must contain 1 to 50 characters, and the date range must be valid.", ErrorType.Validation);
    public static readonly ErrorCode CommunityPaginationInvalid =
        new(6026, "AfterId must be positive.", ErrorType.Validation);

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
    public static readonly ErrorCode ReportFilterInvalid =
        new(7012, "Search must not exceed 200 characters, IDs must contain 1 to 50 characters, and the date range must be valid.", ErrorType.Validation);
    public static readonly ErrorCode ModerationForbidden =
       new(6015, "You do not have permission to modify this job.", ErrorType.Forbidden);
    public static readonly ErrorCode JobNotFound =new(7101, "The job was not found.", ErrorType.NotFound);

    public static readonly ErrorCode ModerationVersionRequired =new(7102, "The expected version is required.", ErrorType.Validation);

    public static readonly ErrorCode ConcurrencyConflict =new(7103,"The job has changed. Reload it before moderating.",ErrorType.Conflict);

    public static readonly ErrorCode ModerationReasonRequired = new(7104,"A reason is required when rejecting a job.",ErrorType.Validation);
    public static readonly ErrorCode ModerationPaginationInvalid =
        new(7105, "Limit must be between 1 and 50, and afterId must be positive.", ErrorType.Validation);
    public static readonly ErrorCode ModerationFilterInvalid =
        new(7106, "Search must not exceed 200 characters, recruiter ID must contain 1 to 50 characters, category ID must be positive, and statuses and the date range must be valid.", ErrorType.Validation);

    public static readonly ErrorCode ReviewForbidden =
        new(7201, "Only managers can view all ratings and reviews.", ErrorType.Forbidden);
    public static readonly ErrorCode ReviewPaginationInvalid =
        new(7202, "Limit must be between 1 and 50, and afterId must be positive.", ErrorType.Validation);
    public static readonly ErrorCode ReviewRatingInvalid =
        new(7203, "Rating must be between 1 and 5.", ErrorType.Validation);
    public static readonly ErrorCode ReviewFilterInvalid =
        new(7204, "JobId must be positive, and user IDs must contain 1 to 50 characters.", ErrorType.Validation);

    public static readonly ErrorCode AnalyticsForbidden =
        new(7301, "You do not have permission to access this dashboard or analytics report.", ErrorType.Forbidden);
    public static readonly ErrorCode AnalyticsDateRangeInvalid =
        new(7302, "Dates must use yyyy-MM-dd, the start must not exceed the end, and the range must not exceed 366 days.", ErrorType.Validation);
    public static readonly ErrorCode AnalyticsFutureDateInvalid =
        new(7303, "The end date must not be in the future in the endpoint's reporting time zone.", ErrorType.Validation);
    public static readonly ErrorCode AnalyticsRoleInvalid =
        new(7304, "Role must be JOBSEEKER or RECRUITER.", ErrorType.Validation);
    public static readonly ErrorCode AnalyticsPaginationInvalid =
        new(7305, "PageNumber must be positive, PageSize must be between 1 and 100, and the page offset must not exceed Int32.MaxValue.", ErrorType.Validation);
    public static readonly ErrorCode AnalyticsCategoryInvalid =
        new(7306, "CategoryId must be a positive integer.", ErrorType.Validation);
    public static readonly ErrorCode AnalyticsRecruiterInvalid =
        new(7307, "RecruiterId must contain 1 to 50 characters.", ErrorType.Validation);
    public static readonly ErrorCode AnalyticsJobStatusInvalid =
        new(7308, "Job status must be Draft, Open, Closed, or Expired.", ErrorType.Validation);
    public static readonly ErrorCode AnalyticsSortInvalid =
        new(7309, "SortBy must be Applications, Hired, or Newest.", ErrorType.Validation);
    public static readonly ErrorCode AnalyticsExportLimitExceeded =
        new(7310, "The report exceeds 10,000 jobs. Narrow the filters before exporting.", ErrorType.Validation);
    public static readonly ErrorCode AnalyticsQueryInvalid =
        new(7311, "The analytics query contains an invalid value.", ErrorType.Validation);

    public static readonly ErrorCode AiModerationInputRequired =
        new(7401, "Analysis input is required.", ErrorType.Validation);
    public static readonly ErrorCode AiModerationContentTypeInvalid =
        new(7402, "Content type must be JOB, POST, COMMENT, or REVIEW.", ErrorType.Validation);
    public static readonly ErrorCode AiModerationTextRequired =
        new(7403, "Content to analyze is required.", ErrorType.Validation);
    public static readonly ErrorCode AiModerationTextTooLong =
        new(7404, "Content to analyze must not exceed 20,000 characters.", ErrorType.Validation);
    public static readonly ErrorCode CommunityAiContentFlagged =
        new(
            7405,
            "The content may violate community guidelines. Please review and revise it.",
            ErrorType.Validation);

    public static readonly ErrorCode AiModerationUnavailable =
        new(
            7406,
            "Content moderation is currently unavailable. Please try again later.",
            ErrorType.Unexpected);
}
