using CampusJob.Application.Features.Jobs.Commands.RecalculateFeaturedScores;
using CampusJob.Application.Features.CandidateEvaluations.Commands.ProcessAiScreeningTasks;
using CampusJob.Application.Features.Jobs.Commands.AutoCompleteOverdueApplications;
using CampusJob.Application.Features.Jobs.Queries.GetJobCriteria;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobCriteria;
using CampusJob.Application.Features.Offers.Queries.GetMyJobOffers;
using CampusJob.Application.Features.Offers.Queries.GetMyJobOfferDetail;
using CampusJob.Application.Features.Offers.Commands.RespondToJobOffer;
using CampusJob.Application.Features.Offers.Commands.ExpireJobOffer;
using CampusJob.Application.Features.Offers.Commands.SendOfferReminder;
using CampusJob.Application.Features.Offers.Queries.GetOfferExpirationCandidates;
using CampusJob.Application.Features.Offers.Queries.GetOfferReminderCandidates;
using CampusJob.Application.Features.Jobs.Queries.GetAutoCompletionCandidates;
using CampusJob.Application.Features.Notifications.Commands.MarkAllNotificationsAsRead;
using CampusJob.Application.Features.Notifications.Commands.BroadcastNotification;
using CampusJob.Application.Features.Notifications.Commands.ClaimNotificationOutbox;
using CampusJob.Application.Features.Notifications.Commands.CompleteNotificationOutbox;
using CampusJob.Application.Features.Notifications.Queries.GetNotificationDispatchCandidates;
using CampusJob.Application.Features.Notifications.Commands.MarkNotificationAsRead;
using CampusJob.Application.Features.Notifications.Queries.GetNotifications;
using CampusJob.Application.Features.Notifications.Queries.GetUnreadNotificationCount;
using CampusJob.Application.Features.Jobs.Commands.SendPostJobReviewReminders;
using CampusJob.Application.Features.Jobs.Commands.SubmitCandidateReview;
using CampusJob.Application.Features.Jobs.Commands.ReportCandidateNoShow;
using CampusJob.Application.Features.Jobs.Commands.ConfirmJobCompletion;
using CampusJob.Application.Features.Jobs.Commands.RejectCandidate;
using CampusJob.Application.Features.Jobs.Commands.SendJobOffer;
using CampusJob.Application.Features.Reviews.Queries.GetCandidateHistoricalReviews;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterCandidateDetail;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterCandidateCvAccess;
using CampusJob.Application.Features.Jobs.Queries.GetJobCandidates;
using CampusJob.Application.Features.Jobs.Commands.ExpireOverdueJobs;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobVisibility;
using CampusJob.Application.Features.Jobs.Commands.CloseJobPosting;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobDetail;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobs;
using CampusJob.Application.Features.Jobs.Commands.CreateJobPosting;
using CampusJob.Application.Features.Jobs.Commands.ManageJobCover;
using CampusJob.Application.Features.Account.Commands.UpdateProfile;
using CampusJob.Application.Features.Account.Commands.UploadAvatar;
using CampusJob.Application.Features.Account.Queries.GetMyProfile;
using CampusJob.Application.Features.AIModerationPolicies.Commands.CreateAIModerationPolicy;
using CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicy;
using CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicyStatus;
using CampusJob.Application.Features.AIModerationPolicies.Queries.GetAIModerationPolicies;
using CampusJob.Application.Features.AIModerationPolicies.Queries.GetAIModerationSummary;
using CampusJob.Application.Features.Analytics.Queries.GetAdminReport;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupSummary;
using CampusJob.Application.Features.Analytics;
using CampusJob.Application.Features.Analytics.Commands.RebuildDailyAnalytics;
using CampusJob.Application.Features.Analytics.Queries.GetAnalyticsOverview;
using CampusJob.Application.Features.Analytics.Queries.GetJobPostingPerformance;
using CampusJob.Application.Features.Analytics.Queries.GetManagerDashboard;
using CampusJob.Application.Features.Analytics.Queries.GetOperationalStatistics;
using CampusJob.Application.Features.Analytics.Queries.GetSystemAdminDashboard;
using CampusJob.Application.Features.Analytics.Queries.GetRecruiterDashboard;
using CampusJob.Application.Features.Analytics.Services;
using CampusJob.Application.Features.Applications.Commands.ApplyForShift;
using CampusJob.Application.Features.Applications.Commands.WithdrawApplication;
using CampusJob.Application.Features.Applications.Queries.GetApplicationDetail;
using CampusJob.Application.Features.Applications.Queries.GetApplicationCvAccess;
using CampusJob.Application.Features.Applications.Queries.GetMyApplications;
using CampusJob.Application.Features.Authentication.Commands.ChangePassword;
using CampusJob.Application.Features.Authentication.Commands.ForgotPassword;
using CampusJob.Application.Features.Authentication.Commands.GoogleLogin;
using CampusJob.Application.Features.Authentication.Commands.Login;
using CampusJob.Application.Features.Authentication.Commands.Logout;
using CampusJob.Application.Features.Authentication.Commands.RefreshToken;
using CampusJob.Application.Features.Authentication.Commands.Register;
using CampusJob.Application.Features.Authentication.Commands.ResendOtp;
using CampusJob.Application.Features.Authentication.Commands.ResetPassword;
using CampusJob.Application.Features.Authentication.Commands.VerifyEmailOtp;
using CampusJob.Application.Features.Authentication.Commands.SendPhoneOtp;
using CampusJob.Application.Features.Authentication.Commands.VerifyPhoneOtp;
using CampusJob.Application.Features.BackupAndRestore;
using CampusJob.Application.Features.BackupAndRestore.Commands.CreateBackup;
using CampusJob.Application.Features.BackupAndRestore.Commands.CreateRestore;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupsDetail;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupsHistory;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetRestoreDetail;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetRestoresHistory;
using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Application.Features.CandidateEvaluations.Services.Scoring;
using CampusJob.Application.Features.Categories.Queries.GetCategories;
using CampusJob.Application.Features.Community.Commands.CreateComment;
using CampusJob.Application.Features.Community.Commands.CreatePost;
using CampusJob.Application.Features.Community.Commands.DeleteComment;
using CampusJob.Application.Features.Community.Commands.DeletePost;
using CampusJob.Application.Features.Community.Commands.DetailPost;
using CampusJob.Application.Features.Community.Commands.LikePost;
using CampusJob.Application.Features.Community.Commands.UnlikePost;
using CampusJob.Application.Features.Community.Commands.UpdateComment;
using CampusJob.Application.Features.Community.Commands.UpdatePost;
using CampusJob.Application.Features.Community.Queries.GetCommunityPosts;
using CampusJob.Application.Features.Community.Queries.GetPostComments;
using CampusJob.Application.Features.Jobs.Queries.GetFeaturedJobs;
using CampusJob.Application.Features.Jobs.Queries.GetJobDetail;
using CampusJob.Application.Features.Jobs.Queries.GetJobsList;
using CampusJob.Application.Features.JobSeekers.Commands.DeleteCv;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.DeletePortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.UploadPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateAddress;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileSkills;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateSelfIntroduction;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.Evidence;
using CampusJob.Application.Features.JobSeekers.Queries.GetWorkExperienceEvidenceAccess;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.CreateWorkExperience;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.UpdateWorkExperience;
using CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.DeleteWorkExperience;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyWorkExperience;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyWorkExperiences;
using CampusJob.Application.Features.JobSeekers.Commands.UploadCv;
using CampusJob.Application.Features.JobSeekers.Queries.GetCurrentCv;
using CampusJob.Application.Features.JobSeekers.Queries.GetCurrentCvAccess;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyProfileWorkspace;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyPublicProfilePreview;
using CampusJob.Application.Features.JobSeekers.Queries.GetProfileSkillOptions;
using CampusJob.Application.Features.Locations.Commands.ConvertAddress;
using CampusJob.Application.Features.Locations.Commands.GeocodeAddress;
using CampusJob.Application.Features.Locations.Commands.ReverseGeocode;
using CampusJob.Application.Features.Matching.Queries.GetMatchingJobs;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeCommunityPost;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Application.Features.Moderation.Commands.DecideJobModeration;
using CampusJob.Application.Features.Moderation.Commands.ModerationJobContent;
using CampusJob.Application.Features.Moderation.Queries.GetHistoryJobs;
using CampusJob.Application.Features.Moderation.Queries.GetPendingJobs;
using CampusJob.Application.Features.Packages.Commands.CreatePackage;
using CampusJob.Application.Features.Packages.Commands.DeletePackage;
using CampusJob.Application.Features.Packages.Commands.PurchasePackage;
using CampusJob.Application.Features.Packages.Commands.TogglePackageVisibility;
using CampusJob.Application.Features.Packages.Commands.UpdatePackage;
using CampusJob.Application.Features.Packages.Queries.GetManagerPackageDetail;
using CampusJob.Application.Features.Packages.Queries.GetManagerPackages;
using CampusJob.Application.Features.Packages.Queries.GetPackageDetail;
using CampusJob.Application.Features.Packages.Queries.GetPackagePurchaseDetail;
using CampusJob.Application.Features.Packages.Queries.GetPackages;
using CampusJob.Application.Features.Payments.Commands.CancelPayment;
using CampusJob.Application.Features.Payments.Commands.DeductPostingQuota;
using CampusJob.Application.Features.Payments.Commands.ProcessWebhook;
using CampusJob.Application.Features.Payments.Queries.ExportTransactionsCsv;
using CampusJob.Application.Features.Payments.Queries.GetManagerTransactions;
using CampusJob.Application.Features.Payments.Queries.GetPaymentStatus;
using CampusJob.Application.Features.Payments.Queries.GetRecruiterQuota;
using CampusJob.Application.Features.Payments.Queries.GetRecruiterQuotaHistory;
using CampusJob.Application.Features.Payments.Queries.GetTransactionHistory;
using CampusJob.Application.Features.Preferences.Commands.UpdatePreferences;
using CampusJob.Application.Features.Preferences.Queries.GetMyPreferences;
using CampusJob.Application.Features.Recruiters.Commands.UpdateMyRecruiterProfile;
using CampusJob.Application.Features.Recruiters.Commands.VerifyRecruiterEkyc;
using CampusJob.Application.Features.Recruiters.Queries.GetMyRecruiterProfile;
using CampusJob.Application.Features.Recruiters.Queries.GetPublicRecruiterProfile;
using CampusJob.Application.Features.Report.Commands.CreateReport;
using CampusJob.Application.Features.Report.Commands.CreationModerationAction;
using CampusJob.Application.Features.Report.Commands.UpdateReportStatus;
using CampusJob.Application.Features.Report.Commands.UploadEvidenceImage;
using CampusJob.Application.Features.Report.Queries.GetReportDetail;
using CampusJob.Application.Features.Report.Queries.GetReports;
using CampusJob.Application.Features.Reviews.Queries.GetReviews;
using CampusJob.Application.Features.SavedJobs.Commands.RemoveSavedJob;
using CampusJob.Application.Features.SavedJobs.Commands.SaveJob;
using CampusJob.Application.Features.SavedJobs.Queries.GetMySavedJobs;
using CampusJob.Application.Features.Schedules.Commands.AddSpecificBusyDate;
using CampusJob.Application.Features.Schedules.Commands.DeleteSpecificBusyDate;
using CampusJob.Application.Features.Schedules.Commands.UpdateWeeklySchedule;
using CampusJob.Application.Features.Schedules.Queries.GetMySchedule;
using CampusJob.Application.Features.SystemLog.Query.GetSystemLogDetail;
using CampusJob.Application.Features.SystemLog.Query.GetSystemLogReport;
using CampusJob.Application.Features.SystemLog.Query.GetSystemLogs;
using CampusJob.Application.Features.Users.Commands.CreateUserAccount;
using CampusJob.Application.Features.Users.Commands.UpdateUserAccountStatus;
using CampusJob.Application.Features.Users.Queries.GetUserAccountDetail;
using CampusJob.Application.Features.Users.Queries.GetUserAccounts;
using Microsoft.Extensions.DependencyInjection;

namespace CampusJob.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<BackupHistoryAccessGuard>();
        services.AddScoped<HistoryQueryValidator>();
        services.AddScoped<CreateBackupValidator>();
        services.AddScoped<CreateBackupHandler>();
        services.AddScoped<CreateRestoreHandler>();
        services.AddScoped<GetBackupsHandler>();
        services.AddScoped<GetBackupSummaryHandler>();
        services.AddScoped<GetBackupDetailHandler>();
        services.AddScoped<GetRestoreHandler>();
        services.AddScoped<GetRestoreDetailHandler>();

        // Dashboards and operational analytics
        services.AddScoped<AnalyticsAccessGuard>();
        services.AddScoped<AnalyticsQueryValidator>();
        services.AddScoped<IAnalyticsAggregator, AnalyticsAggregator>();
        services.AddScoped<HybridAnalyticsAggregator>();
        services.AddScoped<RebuildDailyAnalyticsHandler>();
        services.AddScoped<GetAnalyticsOverviewHandler>();
        services.AddScoped<GetManagerDashboardHandler>();
        services.AddScoped<GetSystemAdminDashboardHandler>();
        services.AddScoped<GetRecruiterDashboardHandler>();
        services.AddScoped<GetAdminReportHandler>();
        services.AddScoped<GetOperationalStatisticsHandler>();
        services.AddScoped<GetJobPostingPerformanceHandler>();

        // System logs
        services.AddScoped<GetSystemLogsValidator>();
        services.AddScoped<GetSystemLogsHandler>();
        services.AddScoped<GetSystemLogDetailValidator>();
        services.AddScoped<GetSystemLogDetailHandler>();
        services.AddScoped<GetSystemLogReportValidator>();
        services.AddScoped<GetSystemLogReportHandler>();

        // Applications
        services.AddScoped<ApplyForShiftValidator>();
        services.AddScoped<ApplyForShiftHandler>();
        services.AddScoped<WithdrawApplicationHandler>();
        services.AddScoped<GetMyApplicationsHandler>();
        services.AddScoped<GetMyJobOffersHandler>();
        services.AddScoped<GetMyJobOfferDetailHandler>();
        services.AddScoped<RespondToJobOfferHandler>();
        services.AddScoped<ExpireJobOfferHandler>();
        services.AddScoped<GetOfferExpirationCandidatesHandler>();
        services.AddScoped<SendOfferReminderHandler>();
        services.AddScoped<GetOfferReminderCandidatesHandler>();
        services.AddScoped<CampusJob.Application.Features.ShiftPairs.CreateShiftPairHandler>();
        services.AddScoped<CampusJob.Application.Features.ShiftPairs.DeleteShiftPairHandler>();
        services.AddScoped<CampusJob.Application.Features.ShiftPairs.GetOfferPairContextHandler>();
        services.AddScoped<CampusJob.Application.Features.ShiftPairs.SetPairReminderHandler>();
        services.AddScoped<CampusJob.Application.Features.ShiftPairs.NotifyPairOutcomeHandler>();
        services.AddScoped<CampusJob.Application.Features.ShiftPairs.CheckPairScheduleConflictHandler>();
        services.AddScoped<GetApplicationDetailHandler>();
        services.AddScoped<GetApplicationCvAccessHandler>();

        // Job Seekers
        services.AddScoped<WorkExperienceValidator>();
        services.AddScoped<WorkExperienceEvidenceValidator>();
        services.AddScoped<UploadWorkExperienceEvidenceHandler>();
        services.AddScoped<DeleteWorkExperienceEvidenceHandler>();
        services.AddScoped<GetWorkExperienceEvidenceAccessHandler>();
        services.AddScoped<CleanupWorkExperienceEvidenceHandler>();
        services.AddScoped<CreateWorkExperienceHandler>();
        services.AddScoped<UpdateWorkExperienceHandler>();
        services.AddScoped<DeleteWorkExperienceHandler>();
        services.AddScoped<GetMyWorkExperienceHandler>();
        services.AddScoped<GetMyWorkExperiencesHandler>();
        services.AddScoped<GetMyProfileWorkspaceHandler>();
        services.AddScoped<GetCurrentCvHandler>();
        services.AddScoped<UploadCvValidator>();
        services.AddScoped<UploadCvHandler>();
        services.AddScoped<DeleteCvHandler>();
        services.AddScoped<GetCurrentCvAccessHandler>();
        services.AddScoped<GetMyPublicProfilePreviewHandler>();
        services.AddScoped<GetProfileSkillOptionsHandler>();
        services.AddScoped<UpdateProfileSkillsValidator>();
        services.AddScoped<UpdateProfileSkillsHandler>();
        services.AddScoped<UpdateSelfIntroductionValidator>();
        services.AddScoped<UpdateSelfIntroductionHandler>();
        services.AddScoped<UpdateAddressHandler>();
        services.AddScoped<UploadPortfolioMediaValidator>();
        services.AddScoped<UploadPortfolioMediaHandler>();
        services.AddScoped<AddPortfolioLinkValidator>();
        services.AddScoped<AddPortfolioLinkHandler>();
        services.AddScoped<ReorderPortfolioMediaValidator>();
        services.AddScoped<ReorderPortfolioMediaHandler>();
        services.AddScoped<DeletePortfolioMediaValidator>();
        services.AddScoped<DeletePortfolioMediaHandler>();

        // Job Preferences
        services.AddScoped<GetMyPreferencesHandler>();
        services.AddScoped<UpdateJobSeekerPreferencesHandler>();

        // Schedule
        services.AddScoped<GetMyScheduleHandler>();
        services.AddScoped<UpdateWeeklyScheduleHandler>();
        services.AddScoped<AddSpecificBusyDateHandler>();
        services.AddScoped<DeleteSpecificBusyDateHandler>();

        // Matching
        services.AddScoped<Features.Matching.Services.IMatchingCoordinator, Features.Matching.Services.MatchingCoordinator>();
        services.AddScoped<GetMatchingJobsHandler>();

        // Packages
        services.AddScoped<GetPackagesHandler>();
        services.AddScoped<GetPackageDetailHandler>();
        services.AddScoped<PurchasePackageValidator>();
        services.AddScoped<PurchasePackageHandler>();
        services.AddScoped<GetPackagePurchaseDetailHandler>();

        services.AddScoped<CreatePackageValidator>();
        services.AddScoped<CreatePackageHandler>();
        services.AddScoped<UpdatePackageValidator>();
        services.AddScoped<UpdatePackageHandler>();
        services.AddScoped<DeletePackageValidator>();
        services.AddScoped<DeletePackageHandler>();
        services.AddScoped<TogglePackageVisibilityValidator>();
        services.AddScoped<TogglePackageVisibilityHandler>();
        services.AddScoped<GetManagerPackagesHandler>();
        services.AddScoped<GetManagerPackageDetailHandler>();

        // Payments
        services.AddScoped<GetPaymentStatusHandler>();
        services.AddScoped<GetRecruiterQuotaHandler>();
        services.AddScoped<GetRecruiterQuotaHistoryHandler>();
        services.AddScoped<GetTransactionHistoryHandler>();
        services.AddScoped<ProcessWebhookHandler>();
        services.AddScoped<CancelPaymentValidator>();
        services.AddScoped<CancelPaymentHandler>();
        services.AddScoped<DeductPostingQuotaValidator>();
        services.AddScoped<DeductPostingQuotaHandler>();
        services.AddScoped<GetManagerTransactionsValidator>();
        services.AddScoped<GetManagerTransactionsHandler>();
        services.AddScoped<ExportTransactionsCsvHandler>();

        // User Accounts
        services.AddScoped<GetUserAccountsValidator>();
        services.AddScoped<GetUserAccountsHandler>();
        services.AddScoped<CreateUserAccountValidator>();
        services.AddScoped<CreateUserAccountHandler>();
        services.AddScoped<GetUserAccountDetailValidator>();
        services.AddScoped<GetUserAccountDetailHandler>();
        services.AddScoped<UpdateUserAccountStatusValidator>();
        services.AddScoped<UpdateUserAccountStatusHandler>();

        // Authentication
        services.AddScoped<RegisterHandler>();
        services.AddScoped<VerifyEmailOtpHandler>();
        services.AddScoped<SendPhoneOtpHandler>();
        services.AddScoped<VerifyPhoneOtpHandler>();
        services.AddScoped<ResendOtpHandler>();
        services.AddScoped<LoginHandler>();
        services.AddScoped<GoogleLoginHandler>();
        services.AddScoped<CompleteGoogleLoginHandler>();
        services.AddScoped<LogoutHandler>();
        services.AddScoped<RefreshTokenHandler>();
        services.AddScoped<ForgotPasswordHandler>();
        services.AddScoped<ResetPasswordHandler>();
        services.AddScoped<ChangePasswordHandler>();

        // Community
        services.AddScoped<GetCommunityPostsHandler>();
        services.AddScoped<CreatePostCommandValidator>();
        services.AddScoped<CreatePostHandler>();
        services.AddScoped<UpdatePostCommandValidator>();
        services.AddScoped<UpdatePostHandler>();
        services.AddScoped<DeletePostHandler>();
        services.AddScoped<LikePostHandler>();
        services.AddScoped<UnlikePostHandler>();
        services.AddScoped<CreateCommentCommandValidator>();
        services.AddScoped<CreateCommentHandler>();
        services.AddScoped<UpdateCommentCommandValidator>();
        services.AddScoped<UpdateCommentHandler>();
        services.AddScoped<DeleteCommentHandler>();
        services.AddScoped<DetailPostHandler>();
        services.AddScoped<GetPostCommentsHandler>();

        // Reviews
        services.AddScoped<GetReviewsHandler>();

        // Reports
        services.AddScoped<CreateReportCommandValidator>();
        services.AddScoped<CreateReportHandler>();
        services.AddScoped<UploadReportEvidenceImageHandler>();
        services.AddScoped<CreateModerationActionValidate>();
        services.AddScoped<CreateModerationActionHandler>();
        services.AddScoped<GetReportsValidator>();
        services.AddScoped<GetReportsHandler>();
        services.AddScoped<GetReportDetailHandler>();
        services.AddScoped<UpdateReportStatusValidator>();
        services.AddScoped<UpdateReportStatusHandler>();

        // AI Moderation Policies
        services.AddScoped<GetAIModerationPoliciesValidator>();
        services.AddScoped<GetAIModerationPoliciesHandler>();
        services.AddScoped<GetAIModerationSummaryHandler>();
        services.AddScoped<CreateAIModerationPolicyValidator>();
        services.AddScoped<CreateAIModerationPolicyHandler>();
        services.AddScoped<UpdateAIModerationPolicyValidator>();
        services.AddScoped<UpdateAIModerationPolicyHandler>();
        services.AddScoped<UpdateAIModerationPolicyStatusValidator>();
        services.AddScoped<UpdateAIModerationPolicyStatusHandler>();

        // Categories, Locations & Jobs Discovery
        services.AddScoped<GeocodeAddressHandler>();
        services.AddScoped<ConvertAddressHandler>();
        services.AddScoped<ReverseGeocodeHandler>();
        services.AddScoped<GetCategoriesHandler>();
        services.AddScoped<GetJobDetailHandler>();
        services.AddScoped<GetFeaturedJobsHandler>();
        services.AddScoped<GetJobsListHandler>();

        // Saved Jobs
        services.AddScoped<SaveJobHandler>();
        services.AddScoped<RemoveSavedJobHandler>();
        services.AddScoped<GetMySavedJobsHandler>();

        // Account Profile (UC-10, UC-11)
        services.AddScoped<GetMyProfileHandler>();
        services.AddScoped<UpdateMyProfileHandler>();
        services.AddScoped<UploadAvatarHandler>();
        services.AddScoped<CampusJob.Application.Features.Community.Commands.UploadPostImage.UploadPostImageHandler>();

        // Recruiter Profile & eKYC Verification
        services.AddScoped<GetMyRecruiterProfileHandler>();
        services.AddScoped<GetPublicRecruiterProfileHandler>();
        services.AddScoped<UpdateMyRecruiterProfileHandler>();
        services.AddScoped<VerifyRecruiterEkycHandler>();
        services.AddScoped<CampusJob.Application.Features.Recruiters.Verification.Commands.SubmitRecruiterVerification.SubmitRecruiterVerificationHandler>();
        services.AddScoped<CampusJob.Application.Features.Recruiters.Verification.Queries.GetMyRecruiterVerification.GetMyRecruiterVerificationHandler>();
        services.AddScoped<CampusJob.Application.Features.Recruiters.Verification.Queries.GetRecruiterVerificationDocumentAccess.GetRecruiterVerificationDocumentAccessHandler>();
        services.AddScoped<CampusJob.Application.Features.Recruiters.Verification.Queries.GetRecruiterVerifications.GetRecruiterVerificationsHandler>();
        services.AddScoped<CampusJob.Application.Features.Recruiters.Verification.Commands.ReviewRecruiterVerification.ReviewRecruiterVerificationHandler>();

        // Jobs
        services.AddSingleton<ICandidateCriterionScoringStrategy, GeneralCriterionScoringStrategy>();
        services.AddSingleton<ICandidateCriterionScoringStrategy, EnglishProficiencyScoringStrategy>();
        services.AddSingleton<ICandidateCriterionScoringStrategy, MathExamScoreScoringStrategy>();
        services.AddSingleton<ICandidateCriterionScoringStrategy, RequiredTutorMathScoringStrategy>();
        services.AddSingleton<ICandidateCriterionScoringStrategy, LowerSecondaryTutoringScoringStrategy>();
        services.AddSingleton<ICandidateCriterionScoringStrategy, TeachingMethodScoringStrategy>();
        services.AddSingleton<ICandidateCriterionScoringStrategy, TeachingScheduleScoringStrategy>();
        services.AddSingleton<ICandidateCriterionScoringStrategy, TeachingCommitmentScoringStrategy>();
        services.AddSingleton<ICandidateCriterionScoringStrategy, FixedTeachingScheduleScoringStrategy>();
        services.AddSingleton<ICandidateCriterionScorer, CandidateCriterionScorer>();
        services.AddScoped<CandidateEvaluationInputBuilder>();
        services.AddScoped<ProcessAiScreeningTasksHandler>();
        services.AddScoped<GetJobCriteriaHandler>();
        services.AddScoped<UpdateJobCriteriaValidator>();
        services.AddScoped<UpdateJobCriteriaHandler>();
        services.AddScoped<GetRecruiterCandidateDetailHandler>();
        services.AddScoped<GetRecruiterCandidateCvAccessHandler>();
        services.AddScoped<GetCandidateHistoricalReviewsHandler>();
        services.AddScoped<CampusJob.Application.Features.Reviews.Queries.GetMyReviews.GetMyReviewsHandler>();
        services.AddScoped<CampusJob.Application.Features.Reviews.Commands.ToggleReviewVisibility.ToggleReviewVisibilityHandler>();
        services.AddScoped<ExpireOverdueJobsHandler>();
        services.AddScoped<RecalculateFeaturedScoresHandler>();
        services.AddScoped<UpdateJobVisibilityHandler>();
        services.AddScoped<CloseJobPostingHandler>();
        services.AddScoped<CampusJob.Application.Features.Jobs.Commands.DeleteDraftJobPosting.DeleteDraftJobPostingHandler>();
        services.AddScoped<UpdateJobPostingValidator>();
        services.AddScoped<UpdateJobPostingHandler>();
        services.AddScoped<CreateJobPostingValidator>();
        services.AddScoped<CreateJobPostingHandler>();
        services.AddScoped<JobCoverHandler>();
        services.AddScoped<GetRecruiterJobsHandler>();
        services.AddScoped<GetRecruiterJobDetailHandler>();
        services.AddScoped<GetJobCandidatesHandler>();
        services.AddScoped<Features.CandidateEvaluations.Services.CandidateScoringSettingsHandler>();
        services.AddScoped<SendJobOfferHandler>();
        services.AddScoped<RejectCandidateHandler>();
        services.AddScoped<ConfirmJobCompletionHandler>();
        services.AddScoped<ReportCandidateNoShowHandler>();
        services.AddScoped<SubmitCandidateReviewHandler>();
        services.AddScoped<AutoCompleteOverdueApplicationsHandler>();
        services.AddScoped<SendPostJobReviewRemindersHandler>();
        services.AddScoped<GetAutoCompletionCandidatesHandler>();

        services.AddScoped<ModerationJobContentValidator>();
        services.AddScoped<ModerationJobContentHandler>();
        services.AddScoped<DecideJobModerationHandler>();
        services.AddScoped<AnalyzeJobValidator>();
        services.AddScoped<AnalyzeJobHandler>();
        services.AddScoped<GetPendingJobsHandler>();
        services.AddScoped<GetHistoryJobsHandler>();
        services.AddScoped<AnalyzeContentPostHandler>();

        // Notifications (UC-13)
        services.AddScoped<BroadcastNotificationHandler>();
        services.AddScoped<ClaimNotificationOutboxHandler>();
        services.AddScoped<CompleteNotificationOutboxHandler>();
        services.AddScoped<RecordNotificationChannelDeliveryHandler>();
        services.AddScoped<GetNotificationDispatchCandidatesHandler>();
        services.AddScoped<GetNotificationsHandler>();
        services.AddScoped<GetUnreadNotificationCountHandler>();
        services.AddScoped<MarkNotificationAsReadHandler>();
        services.AddScoped<MarkAllNotificationsAsReadHandler>();
        services.AddScoped<CampusJob.Application.Features.Notifications.Commands.DeviceTokens.RegisterDeviceTokenHandler>();
        services.AddScoped<CampusJob.Application.Features.Notifications.Commands.DeviceTokens.UnregisterDeviceTokenHandler>();

        // Job Map Discovery (Mốc 1 & Mốc 2) & Journey Evaluation (Mốc 3)
        services.AddScoped<CampusJob.Application.Features.JobDiscovery.Queries.SearchJobDiscovery.SearchJobDiscoveryHandler>();
        services.AddScoped<CampusJob.Application.Features.JobDiscovery.Queries.GetLocationJobs.GetLocationJobsHandler>();
        services.AddScoped<CampusJob.Application.Features.JobDiscovery.Queries.GetAreaCounts.GetAreaCountsHandler>();
        services.AddScoped<CampusJob.Application.Features.JobDiscovery.Queries.GetReferenceAreas.GetReferenceAreasHandler>();
        services.AddScoped<CampusJob.Application.Features.Journeys.Queries.EvaluateJourney.EvaluateJourneyHandler>();
        services.AddScoped<CampusJob.Application.Features.Journeys.Queries.PlanJourneyRoute.PlanJourneyRouteHandler>();
        services.AddScoped<CampusJob.Application.Features.Journeys.Queries.SuggestSecondShift.SuggestSecondShiftHandler>();
        services.AddScoped<CampusJob.Application.Features.Journeys.Queries.CheckWeeklyPair.CheckWeeklyPairHandler>();
        return services;
    }
}
