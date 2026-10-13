namespace CampusJob.API.Configuration;

public static class CorsConfiguration
{
    public const string PolicyName = "CampusJobCorsPolicy";

    public static IServiceCollection AddCustomCors(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddCors(options =>
        {
            options.AddPolicy(PolicyName, builder =>
            {
                builder
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials()
                    .SetIsOriginAllowed(_ => true); // In production specify exact allowed origins
            });
        });

        return services;
    }
}
