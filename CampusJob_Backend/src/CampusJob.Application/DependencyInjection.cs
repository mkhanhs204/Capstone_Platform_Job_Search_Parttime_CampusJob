using CampusJob.Application.Features.Applications.Commands.ApplyForShift;
using CampusJob.Application.Features.Applications.Commands.WithdrawApplication;
using CampusJob.Application.Features.Applications.Queries.GetApplicationDetail;
using CampusJob.Application.Features.Applications.Queries.GetMyApplications;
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
using CampusJob.Application.Features.Matching.Queries;
using Microsoft.Extensions.DependencyInjection;
using CampusJob.Application.Features.Report.Commands.CreateReport;
using CampusJob.Application.Features.Report.Commands.CreationModerationAction;
using CampusJob.Application.Features.Report.Commands.UpdateReportStatus;
using CampusJob.Application.Features.Report.Queries.GetReportDetail;
using CampusJob.Application.Features.Report.Queries.GetReports;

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
