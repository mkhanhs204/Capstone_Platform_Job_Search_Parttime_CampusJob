using CampusJob.Application.Features.Applications.Commands.ApplyForShift;
using CampusJob.Application.Features.Applications.Commands.WithdrawApplication;
using CampusJob.Application.Features.Applications.Queries.GetApplicationDetail;
using CampusJob.Application.Features.Applications.Queries.GetMyApplications;
using CampusJob.Application.Features.Authentication.Commands.ChangePassword;
using CampusJob.Application.Features.Authentication.Commands.ForgotPassword;
using CampusJob.Application.Features.Authentication.Commands.Login;
using CampusJob.Application.Features.Authentication.Commands.Logout;
using CampusJob.Application.Features.Authentication.Commands.RefreshToken;
using CampusJob.Application.Features.Authentication.Commands.Register;
using CampusJob.Application.Features.Authentication.Commands.ResendOtp;
using CampusJob.Application.Features.Authentication.Commands.ResetPassword;
using CampusJob.Application.Features.Authentication.Commands.VerifyEmailOtp;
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
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.DeletePortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.UploadPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateSelfIntroduction;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyProfileWorkspace;
using CampusJob.Application.Features.Matching.Queries;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Application.Features.Moderation.Commands.ModerationJobContent;
using CampusJob.Application.Features.Moderation.Queries.GetHistoryJobs;
using CampusJob.Application.Features.Moderation.Queries.GetPendingJobs;
using CampusJob.Application.Features.Packages.Commands.PurchasePackage;
using CampusJob.Application.Features.Packages.Queries.GetPackageDetail;
using CampusJob.Application.Features.Packages.Queries.GetPackagePurchaseDetail;
using CampusJob.Application.Features.Packages.Queries.GetPackages;
using CampusJob.Application.Features.Packages.Queries.GetRecruiterPurchases;
using CampusJob.Application.Features.Payments.Commands.CancelPayment;
using CampusJob.Application.Features.Payments.Commands.DeductPostingQuota;
using CampusJob.Application.Features.Payments.Commands.ProcessWebhook;
using CampusJob.Application.Features.Payments.Queries.GetPaymentStatus;
using CampusJob.Application.Features.Payments.Queries.GetRecruiterQuota;
using CampusJob.Application.Features.Payments.Queries.GetRecruiterQuotaHistory;
using CampusJob.Application.Features.Payments.Queries.GetTransactionHistory;
using CampusJob.Application.Features.Report.Commands.CreateReport;
using CampusJob.Application.Features.Report.Commands.CreationModerationAction;
using CampusJob.Application.Features.Report.Commands.UpdateReportStatus;
using CampusJob.Application.Features.Report.Queries.GetReportDetail;
using CampusJob.Application.Features.Report.Queries.GetReports;
using CampusJob.Application.Features.Reviews.Queries.GetReviews;
using CampusJob.Application.Features.Users.Commands.CreateUserAccount;
using CampusJob.Application.Features.Users.Commands.UpdateUserAccount;
using CampusJob.Application.Features.Users.Commands.UpdateUserAccountStatus;
using CampusJob.Application.Features.Users.Queries.GetUserAccountDetail;
using CampusJob.Application.Features.Users.Queries.GetUserAccounts;
using CampusJob.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using CampusJob.Application.Features.Analytics;
using CampusJob.Application.Features.BackupAndRestore;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupsDetail;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetBackupsHistory;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetRestoreDetail;
using CampusJob.Application.Features.BackupAndRestore.Queries.GetRestoresHistory;
using CampusJob.Application.Features.Analytics.Services;
using CampusJob.Application.Features.Analytics.Commands.RebuildDailyAnalytics;
using CampusJob.Application.Features.Analytics.Queries.GetAnalyticsOverview;
using CampusJob.Application.Features.Analytics.Queries.GetManagerDashboard;
using CampusJob.Application.Features.Analytics.Queries.GetSystemAdminDashboard;
using CampusJob.Application.Features.Analytics.Queries.GetOperationalStatistics;
using CampusJob.Application.Features.Analytics.Queries.GetJobPostingPerformance;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeCommunityPost;
using CampusJob.Application.Features.SystemLog.Query.GetSystemLogs;
using CampusJob.Application.Features.SystemLog.Query.GetSystemLogDetail;
using CampusJob.Application.Features.SystemLog.Query.GetSystemLogReport;

namespace CampusJob.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<BackupHistoryAccessGuard>();
        services.AddScoped<HistoryQueryValidator>();
        services.AddScoped<GetBackupsHandler>();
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
        services.AddScoped<GetApplicationDetailHandler>();

        // Job Seekers
        services.AddScoped<GetMyProfileWorkspaceHandler>();
        services.AddScoped<UpdateSelfIntroductionValidator>();
        services.AddScoped<UpdateSelfIntroductionHandler>();
        services.AddScoped<UploadPortfolioMediaValidator>();
        services.AddScoped<UploadPortfolioMediaHandler>();
        services.AddScoped<AddPortfolioLinkValidator>();
        services.AddScoped<AddPortfolioLinkHandler>();
        services.AddScoped<ReorderPortfolioMediaValidator>();
        services.AddScoped<ReorderPortfolioMediaHandler>();
        services.AddScoped<DeletePortfolioMediaValidator>();
        services.AddScoped<DeletePortfolioMediaHandler>();

        // Matching
        services.AddScoped<Features.Matching.Services.IMatchingCoordinator, Features.Matching.Services.MatchingCoordinator>();
        services.AddScoped<GetMatchingJobsHandler>();

        // Packages
        services.AddScoped<GetPackagesHandler>();
        services.AddScoped<GetPackageDetailHandler>();
        services.AddScoped<PurchasePackageValidator>();
        services.AddScoped<PurchasePackageHandler>();
        services.AddScoped<GetPackagePurchaseDetailHandler>();
        services.AddScoped<GetRecruiterPurchasesHandler>();

        // Payments
        services.AddScoped<GetPaymentStatusHandler>();
        services.AddScoped<GetRecruiterQuotaHandler>();
        services.AddScoped<GetRecruiterQuotaHistoryHandler>();
        services.AddScoped<GetTransactionHistoryHandler>();
        services.AddScoped<ProcessWebhookHandler>();
        services.AddScoped<CancelPaymentHandler>();
        services.AddScoped<DeductPostingQuotaHandler>();

        // User Accounts
        services.AddScoped<GetUserAccountsValidator>();
        services.AddScoped<GetUserAccountsHandler>();
        services.AddScoped<CreateUserAccountValidator>();
        services.AddScoped<CreateUserAccountHandler>();
        services.AddScoped<GetUserAccountDetailValidator>();
        services.AddScoped<GetUserAccountDetailHandler>();
        services.AddScoped<UpdateUserAccountValidator>();
        services.AddScoped<UpdateUserAccountHandler>();
        services.AddScoped<UpdateUserAccountStatusValidator>();
        services.AddScoped<UpdateUserAccountStatusHandler>();

        // Authentication
        services.AddScoped<RegisterHandler>();
        services.AddScoped<VerifyEmailOtpHandler>();
        services.AddScoped<ResendOtpHandler>();
        services.AddScoped<LoginHandler>();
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
        services.AddScoped<DetailJobHandler>();
        services.AddScoped<GetPostCommentsHandler>();

        // Reviews
        services.AddScoped<GetReviewsHandler>();

        // Reports
        services.AddScoped<CreateReportCommandValidator>();
        services.AddScoped<CreateReportHandler>();
        services.AddScoped<CreateModerationActionValidate>();
        services.AddScoped<CreateModerationActionHandler>();
        services.AddScoped<GetReportsValidator>();
        services.AddScoped<GetReportsHandler>();
        services.AddScoped<GetReportDetailHandler>();
        services.AddScoped<UpdateReportStatusValidator>();
        services.AddScoped<UpdateReportStatusHandler>();
        services.AddScoped<ModerationJobContentValidator>();
        services.AddScoped<ModerationJobContentHandler>();
        services.AddScoped<AnalyzeContentCommandValidator>();
        services.AddScoped<AnalyzeContentHandler>();
        services.AddScoped<GetPendingJobsHandler>();
        services.AddScoped<GetHistoryJobsHandler>();
        services.AddScoped<AnalyzeContentPostHandler>();

        return services;
    }
}
