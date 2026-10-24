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

    // --- Users & Admin Access (1020 - 1029) ---
    public static readonly ErrorCode AdminAccessRequired =
        new(1020, "Only active administrators can perform this action.", ErrorType.Forbidden);

    public static readonly ErrorCode UserAccountNotFound =
        new(1021, "User account was not found.", ErrorType.NotFound);

    public static readonly ErrorCode RoleNotFound =
        new(1022, "Role was not found.", ErrorType.Validation);

    public static readonly ErrorCode CannotModifyAdminAccount =
        new(1023, "Cannot modify an administrator account.", ErrorType.Forbidden);

    public static readonly ErrorCode CannotChangeOwnStatus =
        new(1024, "You cannot change the status of your own account.", ErrorType.Forbidden);

    public static readonly ErrorCode UserAccountAlreadyHasStatus =
        new(1025, "The account already has this status.", ErrorType.Validation);

    // --- Packages, Payments & Posting Quota (5001 - 5025) ---
    public static readonly ErrorCode ManagerAccessRequired =
        new(5001, "Only active managers or administrators can perform this action.", ErrorType.Forbidden);

    public static readonly ErrorCode PackageNotFound =
        new(5002, "Service package was not found.", ErrorType.NotFound);

    public static readonly ErrorCode PackageInactive =
        new(5003, "Service package is inactive and cannot be purchased.", ErrorType.Validation);

    public static readonly ErrorCode PackageNameDuplicate =
        new(5004, "A service package with this name already exists.", ErrorType.Conflict);

    public static readonly ErrorCode PackageHasPurchasesCannotDelete =
        new(5005, "Cannot delete package because purchase transactions exist. Consider deactivating it instead.", ErrorType.Conflict);

    public static readonly ErrorCode PackagePurchaseNotFound =
        new(5006, "Package purchase transaction was not found.", ErrorType.NotFound);

    public static readonly ErrorCode PaymentOrderNotFound =
        new(5010, "Payment order was not found.", ErrorType.NotFound);

    public static readonly ErrorCode PaymentAlreadyCompleted =
        new(5011, "Payment order is already completed.", ErrorType.Validation);

    public static readonly ErrorCode InvalidPaymentWebhookSignature =
        new(5012, "Invalid payment webhook signature.", ErrorType.Validation);

    public static readonly ErrorCode InsufficientPostingQuota =
        new(5013, "Insufficient posting quota. Please purchase a posting package.", ErrorType.Validation);

    public static readonly ErrorCode RecruiterNotFound =
        new(5014, "Recruiter profile was not found.", ErrorType.NotFound);

    public static readonly ErrorCode PaymentOwnershipRequired =
        new(5015, "You do not have permission to access or modify this payment transaction.", ErrorType.Forbidden);

    public static readonly ErrorCode TransactionDateRangeInvalid =
        new(5020, "FromDate must be less than or equal to ToDate.", ErrorType.Validation);

    // --- Community (6004 - 6023) ---
    public static readonly ErrorCode EmailSendingFailed =
        new(1015, "Failed to send verification email. Please try again later.", ErrorType.Unexpected);

    public static readonly ErrorCode JobSeekerNotFound =
        new(2001, "Job Seeker profile was not found.", ErrorType.NotFound);

    public static readonly ErrorCode PreferenceInvalidCategoryIds =
        new(2002, "One or more selected categories do not exist.", ErrorType.Validation);

    public static readonly ErrorCode ScheduleInvalidTimeSlotIds =
        new(2003, "One or more selected time slots do not exist or do not follow the 60-minute weekly grid.", ErrorType.Validation);

    public static readonly ErrorCode SpecificBusyDateAlreadyExists =
        new(2004, "An identical busy time interval already exists on this date.", ErrorType.Conflict);

    public static readonly ErrorCode SpecificBusyDateNotFound =
        new(2005, "The specified busy date entry was not found.", ErrorType.NotFound);

    public static readonly ErrorCode JobNotFound =
        new(3001, "Job posting was not found or is no longer available.", ErrorType.NotFound);

    public static readonly ErrorCode SavedJobNotFound =
        new(3002, "The specified saved job was not found in your saved list.", ErrorType.NotFound);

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

    // --- Reports & Content Moderation (7001 - 7011) ---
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

    // --- AI Moderation Policies (7020 - 7025) ---
    public static readonly ErrorCode AIModerationPolicyNotFound =
        new(7020, "AI moderation policy was not found.", ErrorType.NotFound);
}
