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

    public static readonly ErrorCode MobileRoleNotAllowed =
        new(1026, "This account role is only supported on the Web Portal. Please sign in on the Web Portal.", ErrorType.Forbidden);

    // --- Google Authentication (1030 - 1034) ---
    public static readonly ErrorCode GoogleTokenInvalid =
        new(1030, "Google authentication is invalid or has expired. Please try again.", ErrorType.Unauthenticated);

    public static readonly ErrorCode GoogleAuthUnavailable =
        new(1031, "Google authentication is temporarily unavailable. Please try again later.", ErrorType.Unavailable);

    public static readonly ErrorCode GoogleTicketInvalid =
        new(1032, "Google sign-in has expired. Please select your Google account again.", ErrorType.Unauthenticated);

    public static readonly ErrorCode GoogleAccountAlreadyLinked =
        new(1033, "This account is already linked to a Google identity. Please sign in again.", ErrorType.Conflict);

    public static readonly ErrorCode GoogleAuthNotConfigured =
        new(1034, "Google sign-in has not been configured. Please contact the administrator.", ErrorType.Unavailable);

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

    public static readonly ErrorCode SmsSendingFailed =
        new(1016, "Failed to send verification SMS. Please try again later.", ErrorType.Unexpected);

    public static readonly ErrorCode PhoneAlreadyExists =
        new(1017, "An account with this phone number already exists.", ErrorType.Conflict);

    public static readonly ErrorCode PhoneNumberRequiredForSmsOtp =
        new(1018, "A valid phone number is required to send SMS verification code.", ErrorType.Validation);

    public static readonly ErrorCode PhoneAlreadyVerified =
        new(1019, "This phone number has already been verified.", ErrorType.Validation);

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

    public static readonly ErrorCode SelfIntroductionTooLong =
        new(2010, "Self-introduction cannot exceed 1000 characters.", ErrorType.Validation);

    public static readonly ErrorCode PortfolioMediaNotFound =
        new(2011, "Portfolio media item was not found.", ErrorType.NotFound);

    public static readonly ErrorCode PortfolioMediaIdInvalid =
        new(2012, "Media ID must be greater than zero.", ErrorType.Validation);

    public static readonly ErrorCode PortfolioCaptionTooLong =
        new(2013, "Caption cannot exceed 500 characters.", ErrorType.Validation);

    public static readonly ErrorCode PortfolioUrlRequired =
        new(2014, "URL is required.", ErrorType.Validation);

    public static readonly ErrorCode PortfolioUrlTooLong =
        new(2015, "URL cannot exceed 500 characters.", ErrorType.Validation);

    public static readonly ErrorCode PortfolioUrlInvalid =
        new(2016, "URL must be an absolute HTTP or HTTPS URL.", ErrorType.Validation);

    public static readonly ErrorCode PortfolioFileRequired =
        new(2017, "A non-empty readable file is required.", ErrorType.Validation);

    public static readonly ErrorCode PortfolioFileNameRequired =
        new(2018, "File name is required.", ErrorType.Validation);

    public static readonly ErrorCode PortfolioMediaTypeInvalid =
        new(2019, "Uploaded media must be an image or video.", ErrorType.Validation);

    public static readonly ErrorCode PortfolioContentTypeInvalid =
        new(2020, "Content type must match the selected image or video media type.", ErrorType.Validation);

    public static readonly ErrorCode PortfolioReorderIdsRequired =
        new(2021, "Ordered media IDs are required.", ErrorType.Validation);

    public static readonly ErrorCode PortfolioReorderDuplicateIds =
        new(2022, "Ordered media IDs cannot contain duplicates.", ErrorType.Validation);

    public static readonly ErrorCode PortfolioReorderSetMismatch =
        new(2023, "Ordered media IDs must contain every current portfolio media ID exactly once.", ErrorType.Validation);

    public static readonly ErrorCode ProfileSkillsRequired =
        new(2024, "Skills are required. Use an empty list to remove all selected skills.", ErrorType.Validation);

    public static readonly ErrorCode ProfileSkillIdInvalid =
        new(2025, "Each skill must have a skill ID greater than zero.", ErrorType.Validation);

    public static readonly ErrorCode ProfileSkillDuplicateIds =
        new(2026, "Selected skill IDs cannot contain duplicates.", ErrorType.Validation);

    public static readonly ErrorCode ProfileSkillProficiencyInvalid =
        new(2027, "Proficiency level must be Beginner, Intermediate, Advanced, or null.", ErrorType.Validation);

    public static readonly ErrorCode ProfileSkillNotInCatalogue =
        new(2028, "Every selected skill must exist in the skill catalogue.", ErrorType.Validation);

    public static readonly ErrorCode CvNotFound =
        new(2031, "Current CV was not found.", ErrorType.NotFound);

    public static readonly ErrorCode CvStorageReferenceInvalid =
        new(2032, "The current CV must be migrated to supported protected storage before it can be accessed.", ErrorType.Conflict);

    public static readonly ErrorCode CvFileRequired =
        new(2033, "A non-empty readable CV file is required.", ErrorType.Validation);

    public static readonly ErrorCode CvFileTooLarge =
        new(2034, "The CV file must not exceed 5 MB (5242880 bytes).", ErrorType.Validation);

    public static readonly ErrorCode CvFileNameInvalid =
        new(2035, "The CV file name must contain 1 to 255 characters without control characters.", ErrorType.Validation);

    public static readonly ErrorCode CvFileFormatInvalid =
        new(2036, "The CV must be a PDF with matching file extension, content type, and file content.", ErrorType.Validation);

    public static readonly ErrorCode PortfolioFileTooLarge =
        new(2037, "Uploaded portfolio file exceeds the maximum allowed size (10 MB for images, 50 MB for videos).", ErrorType.Validation);

    public static readonly ErrorCode PortfolioIdempotencyKeyInvalid =
        new(2038, "Idempotency-Key must contain 1 to 128 printable characters without control characters.", ErrorType.Validation);

    public static readonly ErrorCode PortfolioIdempotencyConflict =
        new(2039, "Idempotency-Key was already used with a different portfolio payload.", ErrorType.Conflict);

    // Work experience (04.05)
    public static readonly ErrorCode WorkExperienceNotFound =
        new(2040, "Work experience was not found.", ErrorType.NotFound);
    public static readonly ErrorCode WorkExperienceIdInvalid =
        new(2041, "Work experience ID must be greater than zero.", ErrorType.Validation);
    public static readonly ErrorCode WorkExperienceRoleInvalid =
        new(2042, "Role must contain between 1 and 150 characters.", ErrorType.Validation);
    public static readonly ErrorCode WorkExperienceOrganizationInvalid =
        new(2043, "Organization must contain between 1 and 200 characters.", ErrorType.Validation);
    public static readonly ErrorCode WorkExperienceEmploymentTypeInvalid =
        new(2044, "Employment type must be FullTime, PartTime, Internship, Volunteer, or Other.", ErrorType.Validation);
    public static readonly ErrorCode WorkExperiencePeriodInvalid =
        new(2045, "Start date is required. Current work must have no end date; other work requires an end date on or after its start date.", ErrorType.Validation);
    public static readonly ErrorCode WorkExperienceTextTooLong =
        new(2046, "Recurring shift cannot exceed 500 characters and description cannot exceed 2000 characters.", ErrorType.Validation);
    public static readonly ErrorCode WorkExperienceVersionRequired =
        new(2047, "The current work experience version is required. Reload the record and try again.", ErrorType.Validation);
    public static readonly ErrorCode WorkExperiencePaginationInvalid =
        new(2048, "PageNumber must be positive, PageSize must be between 1 and 100, and the page offset must not exceed Int32.MaxValue.", ErrorType.Validation);

    public static readonly ErrorCode WorkExperienceEvidenceNotFound = new(2050, "Work experience evidence was not found.", ErrorType.NotFound);
    public static readonly ErrorCode WorkExperienceEvidenceLimit = new(2051, "A work experience can have at most three evidence images.", ErrorType.Conflict);
    public static readonly ErrorCode WorkExperienceEvidenceFileRequired = new(2052, "A non-empty readable evidence image is required.", ErrorType.Validation);
    public static readonly ErrorCode WorkExperienceEvidenceTooLarge = new(2053, "An evidence image must not exceed 10 MB.", ErrorType.Validation);
    public static readonly ErrorCode WorkExperienceEvidenceFormatInvalid = new(2054, "Evidence must be JPEG, PNG, or WEBP with matching extension, content type, and file content.", ErrorType.Validation);
    public static readonly ErrorCode WorkExperienceEvidenceNameInvalid = new(2055, "Evidence file name must contain 1 to 255 characters without control characters.", ErrorType.Validation);
    public static readonly ErrorCode WorkExperienceEvidenceReferenceInvalid = new(2056, "The evidence storage reference is invalid.", ErrorType.Conflict);

    // 03 — Candidate Evaluation, Applications, Offers & Reviews (3000 - 3099)
    public static readonly ErrorCode ApplicationNotFound =
        new(3001, "The application was not found for this job posting.", ErrorType.NotFound);

    public static readonly ErrorCode ApplicationInvalidStateTransition =
        new(3002, "The application cannot be transitioned from its current status.", ErrorType.Conflict);

    public static readonly ErrorCode ShiftAlreadyStartedCannotOffer =
        new(3003, "Cannot send a job offer because the work shift has already started or passed.", ErrorType.Conflict);
    
    public static readonly ErrorCode ShiftVacanciesFull =
        new(3004, "Cannot send a job offer because all vacancies for this shift are currently confirmed or reserved by active offers.", ErrorType.Conflict);
    
    public static readonly ErrorCode ShiftNotStartedCannotMarkOutcome =
        new(3005, "Cannot confirm completion or report no-show before the scheduled work shift has started.", ErrorType.Conflict);
    
    public static readonly ErrorCode ShiftNotEndedCannotComplete =
        new(3006, "Cannot confirm job completion before the scheduled work shift has ended.", ErrorType.Conflict);
    
    public static readonly ErrorCode NoShowReasonRequired =
        new(3007, "A reason or explanation is required when reporting a candidate no-show.", ErrorType.Validation);
    
    public static readonly ErrorCode NoShowReasonTooLong =
        new(3008, "The no-show reason cannot exceed 500 characters.", ErrorType.Validation);
    
    public static readonly ErrorCode RejectionReasonTooLong =
        new(3009, "The rejection reason cannot exceed 500 characters.", ErrorType.Validation);
    
    public static readonly ErrorCode ReviewRequiresCompletedApplication =
        new(3010, "A rating and review can only be submitted after the application reaches COMPLETED status.", ErrorType.Conflict);
    
    public static readonly ErrorCode ReviewAlreadySubmitted =
        new(3011, "A review has already been submitted for this application.", ErrorType.Conflict);
    
    public static readonly ErrorCode ReviewCommentTooLong =
        new(3012, "The review comment cannot exceed 1000 characters.", ErrorType.Validation);
    
    public static readonly ErrorCode CandidateFilterPaginationInvalid =
        new(3013, "PageNumber must be at least 1 and PageSize must be between 1 and 50.", ErrorType.Validation);

    public static readonly ErrorCode JobCriterionNotFound =
        new(3014, "One or more specified screening criteria do not belong to this job posting.", ErrorType.NotFound);

    public static readonly ErrorCode InvalidAiMatchFilterMode =
        new(3015, "MatchMode must be either 'AND' or 'OR'.", ErrorType.Validation);

    public static readonly ErrorCode DuplicateJobCriterionName =
        new(3016, "Duplicate criterion names are not allowed within the same job posting.", ErrorType.Validation);

    public static readonly ErrorCode ApplicationHistoryPaginationInvalid =
        new(3017, "PageNumber must be at least 1, PageSize must be between 1 and 50, and the page offset must not exceed Int32.MaxValue.", ErrorType.Validation);

    public static readonly ErrorCode ApplicationHistoryStatusInvalid =
        new(3018, "The application status filter is invalid.", ErrorType.Validation);

    public static readonly ErrorCode ApplicationCvSnapshotNotFound =
        new(3019, "No CV snapshot was submitted with this application.", ErrorType.NotFound);

    public static readonly ErrorCode ApplicationAlreadyExists =
        new(3020, "You have already applied to this shift.", ErrorType.Conflict);
    public static readonly ErrorCode ApplicationTargetInvalid =
        new(3033, "The application target identifiers are invalid or do not belong to the selected job.", ErrorType.Validation);
    public static readonly ErrorCode ApplicationTargetNotSupported =
        new(3034, "Application submission for this job type is not enabled yet.", ErrorType.Conflict);
    public static readonly ErrorCode ApplicationShiftUnavailable =
        new(3021, "The selected shift has already started or has an invalid time range.", ErrorType.Conflict);
    public static readonly ErrorCode ApplicationConfirmedShiftConflict =
        new(3022, "The selected shift overlaps another confirmed shift.", ErrorType.Conflict);
    public static readonly ErrorCode ApplicationShiftIdInvalid =
        new(3023, "JobTimeSlotId must be greater than zero.", ErrorType.Validation);
    public static readonly ErrorCode ApplicationCoverNoteTooLong =
        new(3024, "Cover note cannot exceed 1000 characters.", ErrorType.Validation);
    public static readonly ErrorCode ApplicationConcurrencyConflict =
        new(3025, "The application has changed. Reload it before trying again.", ErrorType.Conflict);
    public static readonly ErrorCode OfferInboxPaginationInvalid =
        new(3026, "PageNumber must be at least 1, PageSize must be between 1 and 50, and the page offset must not exceed Int32.MaxValue.", ErrorType.Validation);
    public static readonly ErrorCode OfferInboxStatusInvalid =
        new(3027, "The offer inbox status filter is invalid.", ErrorType.Validation);
    public static readonly ErrorCode OfferTermsInvalid =
        new(3028, "The offer or reservation has invalid terms. Reload or request data repair.", ErrorType.Conflict);
    public static readonly ErrorCode OfferResponseExpired =
        new(3029, "The offer response deadline has been reached.", ErrorType.Conflict);
    public static readonly ErrorCode OfferImpactChanged =
        new(3030, "The confirmation impact has changed. Review the latest impact before confirming.", ErrorType.Conflict);
    public static readonly ErrorCode OfferImpactVersionRequired =
        new(3031, "A valid impact version from the offer detail is required.", ErrorType.Validation);
    public static readonly ErrorCode NoShowNotSupportedForProject =
        new(3032, "No-show reporting is not supported for deadline-based projects.", ErrorType.Conflict);

    public static readonly ErrorCode JobNoLongerAcceptingOffers =
        new(3035, "Cannot confirm this offer because the job posting is no longer open.", ErrorType.Conflict);

    public static readonly ErrorCode OutcomeGracePeriodExpired =
        new(3036, "The 72-hour window after shift completion has expired. You can no longer manually confirm completion or report no-show.", ErrorType.Conflict);

    public static readonly ErrorCode NoShowReasonTooShort =
        new(3037, "The no-show reason must be at least 5 characters long.", ErrorType.Validation);

    public static readonly ErrorCode ShiftPairNotFound =
        new(3038, "The shift pair was not found.", ErrorType.NotFound);

    public static readonly ErrorCode ShiftPairInvalid =
        new(3039, "These two shifts cannot be paired.", ErrorType.Conflict);

    public static readonly ErrorCode ShiftPairSecondaryTaken =
        new(3040, "This shift is already paired with another shift.", ErrorType.Conflict);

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

    public static readonly ErrorCode SavedJobNotFound =
        new(4012, "The specified saved job was not found in your saved list.", ErrorType.NotFound);

    public static readonly ErrorCode OnlyOpenJobCanBeClosed =
        new(4016, "Only open job postings can be closed.", ErrorType.Validation);

    public static readonly ErrorCode CannotCloseModeratedJob =
        new(4017, "Cannot close a job posting that is currently under moderation review or requires changes.", ErrorType.Validation);

    public static readonly ErrorCode CannotCloseJobWithActiveOffers =
        new(4018, "Cannot close this job posting while there are active offers awaiting candidate response.", ErrorType.Conflict);

    public static readonly ErrorCode JobDeadlineCannotPrecedeActiveOffers =
        new(4019, "Cannot shorten the job expiration or project deadline earlier than an active offer's response deadline.", ErrorType.Conflict);

    public static readonly ErrorCode AppliedJobCannotBeModified =
        new(4020, "Cannot edit this job posting because candidates have already applied. You can close the job or create a new posting instead.", ErrorType.Conflict);

    public static readonly ErrorCode ProjectDeliveryDeadlineConflictsWithOffer =
        new(4021, "The delivery deadline cannot be earlier than an active offer response deadline.", ErrorType.Conflict);

    public static readonly ErrorCode ProjectRecruitmentDeadlineConflictsWithOffer =
        new(4022, "The recruitment deadline cannot be earlier than an active offer response deadline.", ErrorType.Conflict);

    public static readonly ErrorCode AppliedJobCoreTermsCannotBeModified =
        new(4023, "Cannot modify core job terms (category, salary, location, deadlines, vacancies, or shifts) after candidates have applied. Only title, description, and requirements can be updated.", ErrorType.Conflict);

    public static readonly ErrorCode DraftJobLimitReached =
        new(4024, "You have reached the maximum limit of 10 draft job postings. Please publish or delete existing drafts before creating a new one.", ErrorType.Conflict);

    public static readonly ErrorCode OnlyDraftJobCanBeDeleted =
        new(4025, "Only draft job postings can be deleted.", ErrorType.Validation);

    public static readonly ErrorCode RecruiterContactMethodRequired =
        new(4026, "Vui lòng cập nhật số điện thoại hoặc email liên lạc trong hồ sơ nhà tuyển dụng trước khi đăng tin.", ErrorType.Validation);

    public static readonly ErrorCode RecruiterProfileIncomplete =
        new(4027, "Vui lòng hoàn thiện đầy đủ hồ sơ nhà tuyển dụng (địa chỉ làm việc, phương thức liên lạc và phần giới thiệu & nhu cầu công việc) trước khi đăng tin.", ErrorType.Validation);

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
        new(6012, "Post content must not exceed 1000 characters.", ErrorType.Validation);

    public static readonly ErrorCode CommunityPostTypeRequired =
        new(6013, "Post type is required.", ErrorType.Validation);

    public static readonly ErrorCode CommunityPostTypeInvalid =
        new(6014, "Post type must be Experience, Tip, or Warning.", ErrorType.Validation);

    public static readonly ErrorCode CommentContentRequired =
        new(6020, "Comment content is required and must not be blank.", ErrorType.Validation);

    public static readonly ErrorCode CommentContentTooLong =
        new(6021, "Comment content must not exceed 200 characters.", ErrorType.Validation);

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
    public static readonly ErrorCode ReportFilterInvalid =
        new(7012, "Search must not exceed 200 characters, IDs must contain 1 to 50 characters, and the date range must be valid.", ErrorType.Validation);
    public static readonly ErrorCode CannotReportOwnContent =
        new(7013, "Bạn không thể báo cáo nội dung hoặc tài khoản của chính mình.", ErrorType.Conflict);
    public static readonly ErrorCode ReportEvidenceRequired =
        new(7014, "Vui lòng tải lên 1 ảnh làm bằng chứng vi phạm.", ErrorType.Validation);
    public static readonly ErrorCode ReportEvidenceInvalid =
        new(7015, "Ảnh bằng chứng không hợp lệ hoặc chỉ được đính kèm tối đa 1 ảnh.", ErrorType.Validation);
    public static readonly ErrorCode ModerationForbidden =
       new(6015, "You do not have permission to modify this job.", ErrorType.Forbidden);

    public static readonly ErrorCode BackupNameAlreadyExists =
        new(7501, "A backup with this name already exists.", ErrorType.Conflict);

    public static readonly ErrorCode BackupUnavailable =
        new(7502, "Database backup is disabled or has not been configured.", ErrorType.Unavailable);

    public static readonly ErrorCode ModerationVersionRequired =
        new(7102, "The expected version is required.", ErrorType.Validation);

    public static readonly ErrorCode ConcurrencyConflict =
        new(7103, "The job has changed. Reload it before moderating.", ErrorType.Conflict);

    public static readonly ErrorCode ModerationReasonRequired =
        new(7104, "A reason is required when rejecting a job.", ErrorType.Validation);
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
    public static readonly ErrorCode ReviewNotFound =
        new(7205, "Không tìm thấy đánh giá cần cập nhật.", ErrorType.NotFound);
    public static readonly ErrorCode ReviewModerationReasonRequired =
        new(7206, "Vui lòng nhập lý do ẩn đánh giá từ 5 đến 500 ký tự.", ErrorType.Validation);
    public static readonly ErrorCode ReviewModerationReasonTooLong =
        new(7207, "Lý do kiểm duyệt đánh giá không được vượt quá 500 ký tự.", ErrorType.Validation);
    public static readonly ErrorCode ReviewNotSupportedForOfflineShift =
        new(7208, "Công việc theo ca làm trực tiếp không áp dụng chức năng đánh giá công khai.", ErrorType.Conflict);
    public static readonly ErrorCode ReviewSubmissionWindowExpired =
        new(7209, "Đã quá thời hạn 14 ngày để gửi đánh giá cho công việc này.", ErrorType.Conflict);
    public static readonly ErrorCode ReviewReportAlreadyExists =
        new(7210, "Bạn đã gửi khiếu nại cho đánh giá này trước đó.", ErrorType.Conflict);
    public static readonly ErrorCode ReviewReportForbidden =
        new(7211, "Chỉ ứng viên nhận đánh giá mới có quyền khiếu nại đánh giá này.", ErrorType.Forbidden);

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
            ErrorType.Unavailable);

    // --- AI Moderation Policies (7020 - 7025) ---
    public static readonly ErrorCode AIModerationPolicyNotFound =
        new(7020, "AI moderation policy was not found.", ErrorType.NotFound);

    public static readonly ErrorCode ProtectedDocumentStorageNotConfigured =
        new(8101, "Protected document storage is not configured.", ErrorType.Unexpected);

    public static readonly ErrorCode ProtectedDocumentAccessConfigurationInvalid =
        new(8102, "Protected document access configuration is invalid.", ErrorType.Unexpected);

    public static readonly ErrorCode ProtectedDocumentUploadFailed =
        new(8103, "The protected document could not be uploaded.", ErrorType.Unexpected);

    public static readonly ErrorCode ProtectedDocumentCleanupFailed =
        new(8104, "The uncommitted protected document could not be removed.", ErrorType.Unexpected);

    public static readonly ErrorCode MediaStorageNotConfigured =
        new(8201, "Media storage is not configured.", ErrorType.Unavailable);
    public static readonly ErrorCode MediaUploadFailed =
        new(8202, "The media file could not be uploaded. Please try again later.", ErrorType.Unavailable);
    public static readonly ErrorCode MediaCleanupFailed =
        new(8203, "The media file could not be removed from storage.", ErrorType.Unavailable);

    // --- 8000–8999: Locations, Geocoding & External Services ---
    public static readonly ErrorCode AddressRequired =
        new(8001, "Address is required and cannot be blank.", ErrorType.Validation);

    public static readonly ErrorCode GeocodingFailed =
        new(8002, "Could not resolve coordinates for the provided address.", ErrorType.Validation);
    public static readonly ErrorCode RestoreUnavailable =
new(
    7503,
    "Database restore is disabled or has not been configured.",
    ErrorType.Unavailable);

    public static readonly ErrorCode BackupNotRestorable =
        new(
            7504,
            "The selected backup is not ready for restoration.",
            ErrorType.Conflict);

    // --- 9000-9099: Notifications ---
    public static readonly ErrorCode NotificationNotFound =
        new(9001, "The requested notification was not found.", ErrorType.NotFound);

    public static readonly ErrorCode NotificationTargetRoleInvalid =
        new(9002, "Target role must be ALL, JOBSEEKER, RECRUITER, or MANAGER.", ErrorType.Validation);
    public static readonly ErrorCode NotificationTitleInvalid =
        new(9003, "Notification title must contain between 3 and 255 characters.", ErrorType.Validation);
    public static readonly ErrorCode NotificationContentInvalid =
        new(9004, "Notification content must contain between 5 and 5000 characters.", ErrorType.Validation);
    public static readonly ErrorCode NotificationTypeInvalid =
        new(9005, "Notification type must not exceed 50 characters.", ErrorType.Validation);
    public static readonly ErrorCode NotificationRecipientsNotFound =
        new(9006, "No eligible notification recipients were found.", ErrorType.Validation);
    public static readonly ErrorCode NotificationGroupForbidden =
        new(9007, "You can only manage your own notification group.", ErrorType.Forbidden);
    public static readonly ErrorCode NotificationEventInvalid =
        new(9008, "Notification event data is invalid.", ErrorType.Validation);
    public static readonly ErrorCode NotificationEventConflict =
        new(9009, "This notification event already exists. Reload the committed state before retrying.", ErrorType.Conflict);
    public static readonly ErrorCode NotificationOutboxNotDispatchable =
        new(9010, "This outbox record requires review before it can be dispatched.", ErrorType.Conflict);

    // --- 9100-9199: Recruiter Verification ---
    public static readonly ErrorCode RecruiterVerificationRequestNotFound =
        new(9101, "Recruiter verification request was not found.", ErrorType.NotFound);
    public static readonly ErrorCode RecruiterVerificationAlreadyPending =
        new(9102, "You already have a verification request pending manager review.", ErrorType.Conflict);
    public static readonly ErrorCode RecruiterVerificationDocumentNotFound =
        new(9103, "Verification document was not found.", ErrorType.NotFound);
    public static readonly ErrorCode RecruiterVerificationDocumentFormatInvalid =
        new(9104, "Verification documents only support JPG, PNG, WEBP, or PDF up to 5 MB.", ErrorType.Validation);
    public static readonly ErrorCode RecruiterVerificationDocumentForbidden =
        new(9105, "You do not have permission to access this verification document.", ErrorType.Forbidden);
    public static readonly ErrorCode RecruiterVerificationInvalidDecision =
        new(9106, "Verification review decision must be APPROVED, CHANGES_REQUESTED, REJECTED, or REVOKED.", ErrorType.Validation);
    public static readonly ErrorCode RecruiterVerificationReasonRequired =
        new(9107, "A reason or feedback note is required when requesting changes, rejecting, or revoking verification.", ErrorType.Validation);
    public static readonly ErrorCode RecruiterVerificationInvalidTransition =
        new(9108, "This verification request cannot transition from its current status.", ErrorType.Conflict);
}
