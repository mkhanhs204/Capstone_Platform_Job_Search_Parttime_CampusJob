using CampusJob.Application.Features.Applications.Commands.ApplyForShift;
using CampusJob.Application.Features.Applications.Commands.WithdrawApplication;
using CampusJob.Application.Features.Applications.Queries.GetApplicationDetail;
using CampusJob.Application.Features.Applications.Queries.GetMyApplications;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.DeletePortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.UploadPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateSelfIntroduction;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyProfileWorkspace;
using CampusJob.Application.Features.Matching.Queries;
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

        return services;
    }
}
