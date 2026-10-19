using CampusJob.API.Configuration;
using CampusJob.Application;
using CampusJob.Infrastructure;

namespace CampusJob.API.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCampusJobServices(this IServiceCollection services, IConfiguration configuration)
    {
        // Add Application Layer Services
        services.AddApplication();

        // Add Infrastructure Layer Services
        services.AddInfrastructure(configuration);

        // Add API Layer Services (CORS, JWT, SignalR, Authorization)
        services.AddCustomCors(configuration);
        services.AddJwtAuthentication(configuration);
        services.AddCustomAuthorization();
        services.AddCustomSignalR();

        // Current User & HttpContext
        services.AddHttpContextAccessor();
        services.AddScoped<CampusJob.Application.Abstractions.Common.ICurrentUser, CampusJob.API.Services.CurrentUser>();

        return services;
    }
}
