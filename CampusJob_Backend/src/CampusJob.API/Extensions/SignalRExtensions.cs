using CampusJob.API.Hubs;
using CampusJob.API.Realtime;
using CampusJob.Application.Abstractions.Realtime;

namespace CampusJob.API.Extensions;

public static class SignalRExtensions
{
    public static IServiceCollection AddCustomSignalR(this IServiceCollection services)
    {
        services.AddSignalR();
        services.AddScoped<IRealtimeNotifier, SignalRNotificationPublisher>();
        return services;
    }

    public static IEndpointRouteBuilder MapCustomSignalRHubs(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHub<NotificationHub>("/hubs/notifications", options =>
            options.CloseOnAuthenticationExpiration = true).RequireAuthorization();
        return endpoints;
    }
}
