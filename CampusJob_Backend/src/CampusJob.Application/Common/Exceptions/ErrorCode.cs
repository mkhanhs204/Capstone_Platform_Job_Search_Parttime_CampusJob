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

    // --- 4000–4999: Jobs Discovery & Management ---
    public static readonly ErrorCode JobNotFound =
        new(4001, "The job posting was not found.", ErrorType.NotFound);

    public static readonly ErrorCode JobForbidden =
        new(4002, "You do not have permission to modify this job posting.", ErrorType.Forbidden);

    public static readonly ErrorCode JobShiftNotFound =
        new(4003, "The specified work shift does not belong to this job posting.", ErrorType.NotFound);

    public static readonly ErrorCode CategoryNotFound =
        new(4004, "The selected category does not exist.", ErrorType.Validation);

    public static readonly ErrorCode SkillNotFound =
        new(4005, "One or more selected skills do not exist.", ErrorType.Validation);

    public static readonly ErrorCode JobStatusNotEditable =
        new(4006, "Closed or expired job postings cannot be edited.", ErrorType.Validation);

    public static readonly ErrorCode AppliedShiftCannotBeDeleted =
        new(4007, "Cannot delete a work shift that already has candidate applications.", ErrorType.Conflict);

    public static readonly ErrorCode AppliedShiftTimeCannotBeChanged =
        new(4008, "Cannot change the work date, start time, or end time of a shift that already has candidate applications.", ErrorType.Conflict);

    public static readonly ErrorCode ShiftVacanciesBelowReservedCount =
        new(4009, "Shift vacancies cannot be reduced below the number of confirmed or active offered candidates.", ErrorType.Conflict);

    public static readonly ErrorCode AppliedJobCriteriaCannotBeModified =
        new(4010, "Custom AI screening criteria cannot be altered or removed once applications have been submitted.", ErrorType.Conflict);

    public static readonly ErrorCode CannotUnhideRejectedJob =
        new(4011, "Cannot unhide a job posting that was rejected by AI or Manager moderation.", ErrorType.Validation);

    // --- 5000–5999: Payments, Packages & Posting Quota ---
    public static readonly ErrorCode RecruiterProfileNotFound =
        new(5001, "Recruiter profile not found.", ErrorType.NotFound);

    public static readonly ErrorCode InsufficientNormalQuota =
        new(5002, "You do not have enough NORMAL posting quota. Please purchase a posting package or save as draft.", ErrorType.Validation);

    public static readonly ErrorCode InsufficientUrgentQuota =
        new(5003, "You do not have enough Urgent posting quota. Please purchase a posting package or save as draft.", ErrorType.Validation);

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

    // --- 8000–8999: Locations, Geocoding & External Services ---
    public static readonly ErrorCode GeocodingFailed =
        new(8001, "Could not determine the location coordinates for the provided address.", ErrorType.Validation);
}
