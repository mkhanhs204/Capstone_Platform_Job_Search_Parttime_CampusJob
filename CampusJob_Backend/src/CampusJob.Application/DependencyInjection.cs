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
using CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileSkills;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileVisibility;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyProfileWorkspace;
using CampusJob.Application.Features.JobSeekers.Queries.GetCurrentCv;
using CampusJob.Application.Features.JobSeekers.Queries.GetCurrentCvAccess;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyPublicProfilePreview;
using CampusJob.Application.Features.JobSeekers.Queries.GetProfileSkillOptions;
using CampusJob.Application.Features.Matching.Queries;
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
using CampusJob.Application.Features.Users.Commands.CreateUserAccount;
using CampusJob.Application.Features.Users.Commands.UpdateUserAccount;
using CampusJob.Application.Features.Users.Commands.UpdateUserAccountStatus;
using CampusJob.Application.Features.Users.Queries.GetUserAccountDetail;
using CampusJob.Application.Features.Users.Queries.GetUserAccounts;
using Microsoft.Extensions.DependencyInjection;
using CampusJob.Application.Features.JobSeekers.Commands.DeleteCv;
using CampusJob.Application.Features.JobSeekers.Commands.UploadCv;

namespace CampusJob.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Applications
        services.AddScoped<ApplyForShiftValidator>();
        services.AddScoped<ApplyForShiftHandler>();
        services.AddScoped<WithdrawApplicationHandler>();
        services.AddScoped<GetMyApplicationsHandler>();
        services.AddScoped<GetApplicationDetailHandler>();

        // Job Seekers
        services.AddScoped<GetMyProfileWorkspaceHandler>();
        services.AddScoped<GetCurrentCvHandler>();
        services.AddScoped<UploadCvValidator>();
        services.AddScoped<UploadCvHandler>();
        services.AddScoped<DeleteCvHandler>();
        services.AddScoped<GetCurrentCvAccessHandler>();
        services.AddScoped<GetMyPublicProfilePreviewHandler>();
        services.AddScoped<GetProfileSkillOptionsHandler>();
        services.AddScoped<UpdateProfileVisibilityValidator>();
        services.AddScoped<UpdateProfileVisibilityHandler>();
        services.AddScoped<UpdateProfileSkillsValidator>();
        services.AddScoped<UpdateProfileSkillsHandler>();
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

        // Reports
        services.AddScoped<CreateReportCommandValidator>();
        services.AddScoped<CreateReportHandler>();
        services.AddScoped<CreateModerationActionValidate>();
        services.AddScoped<CreateModerationActionHandler>();
        services.AddScoped<GetReportsHandler>();
        services.AddScoped<GetReportDetailHandler>();
        services.AddScoped<UpdateReportStatusHandler>();
        return services;
    }
}
