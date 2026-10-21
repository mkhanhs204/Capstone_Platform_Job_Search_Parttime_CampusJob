using CampusJob.Application.Features.Applications.Commands.ApplyForShift;
using CampusJob.Application.Features.Applications.Commands.WithdrawApplication;
using CampusJob.Application.Features.Applications.Queries.GetApplicationDetail;
using CampusJob.Application.Features.Applications.Queries.GetMyApplications;
using CampusJob.Application.Features.Community.Commands.CreatePost;
using CampusJob.Application.Features.Community.Commands.DeletePost;
using CampusJob.Application.Features.Community.Commands.LikePost;
using CampusJob.Application.Features.Community.Commands.UnlikePost;
using CampusJob.Application.Features.Community.Commands.UpdatePost;
using CampusJob.Application.Features.Community.Queries.GetCommunityPosts;
using CampusJob.Application.Features.Matching.Queries;
using CampusJob.Application.Features.Packages.Commands.CreatePackage;
using CampusJob.Application.Features.Packages.Commands.DeletePackage;
using CampusJob.Application.Features.Packages.Commands.PurchasePackage;
using CampusJob.Application.Features.Packages.Commands.TogglePackageVisibility;
using CampusJob.Application.Features.Packages.Commands.UpdatePackage;
using CampusJob.Application.Features.Packages.Queries.GetPackageDetail;
using CampusJob.Application.Features.Packages.Queries.GetPackagePurchaseDetail;
using CampusJob.Application.Features.Packages.Queries.GetPackages;
using CampusJob.Application.Features.Packages.Queries.GetRecruiterPurchases;
using CampusJob.Application.Features.Payments.Commands.CancelPayment;
using CampusJob.Application.Features.Payments.Commands.DeductPostingQuota;
using CampusJob.Application.Features.Payments.Commands.ProcessWebhook;
using CampusJob.Application.Features.Payments.Queries.ExportTransactionsCsv;
using CampusJob.Application.Features.Payments.Queries.GetManagerTransactions;
using CampusJob.Application.Features.Payments.Queries.GetPaymentStatus;
using CampusJob.Application.Features.Payments.Queries.GetRecruiterQuota;
using CampusJob.Application.Features.Payments.Queries.GetRecruiterQuotaHistory;
using CampusJob.Application.Features.Payments.Queries.GetTransactionHistory;
using CampusJob.Application.Features.Users.Commands.CreateUserAccount;
using CampusJob.Application.Features.Users.Commands.UpdateUserAccount;
using CampusJob.Application.Features.Users.Commands.UpdateUserAccountStatus;
using CampusJob.Application.Features.Users.Queries.GetUserAccountDetail;
using CampusJob.Application.Features.Users.Queries.GetUserAccounts;
using Microsoft.Extensions.DependencyInjection;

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
        services.AddScoped<CreatePackageValidator>();
        services.AddScoped<CreatePackageHandler>();
        services.AddScoped<UpdatePackageValidator>();
        services.AddScoped<UpdatePackageHandler>();
        services.AddScoped<DeletePackageValidator>();
        services.AddScoped<DeletePackageHandler>();
        services.AddScoped<TogglePackageVisibilityValidator>();
        services.AddScoped<TogglePackageVisibilityHandler>();

        // Payments
        services.AddScoped<GetPaymentStatusHandler>();
        services.AddScoped<GetRecruiterQuotaHandler>();
        services.AddScoped<GetRecruiterQuotaHistoryHandler>();
        services.AddScoped<GetTransactionHistoryHandler>();
        services.AddScoped<ProcessWebhookHandler>();
        services.AddScoped<CancelPaymentHandler>();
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
        services.AddScoped<UpdateUserAccountValidator>();
        services.AddScoped<UpdateUserAccountHandler>();
        services.AddScoped<UpdateUserAccountStatusValidator>();
        services.AddScoped<UpdateUserAccountStatusHandler>();

        return services;
    }
}
