using CampusJob.Application.Abstractions.Caching;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Caching;
using CampusJob.Infrastructure.Common;
using CampusJob.Infrastructure.Integrations.Cloudinary;
using CampusJob.Infrastructure.Integrations.Firebase;
using CampusJob.Infrastructure.Integrations.Gemini;
using CampusJob.Infrastructure.Integrations.GoogleMaps;
using CampusJob.Infrastructure.Integrations.PayOS;
using CampusJob.Infrastructure.Integrations.Resend;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using CampusJob.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // Persistence
        var connectionString = configuration.GetConnectionString("MyCnn")
            ?? configuration.GetConnectionString("DefaultConnection")
            ?? "Server=localhost;Port=3306;Database=campusjob;Uid=root;Pwd=sa123;Charset=utf8mb4;";

        services.AddDbContext<CampusJobDbContext>((serviceProvider, options) =>
        {
            options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 21)), mysql => mysql.UseNetTopologySuite());
        });

        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<IJobRepository, JobRepository>();
        services.AddScoped<IShiftRepository, ShiftRepository>();
        services.AddScoped<IApplicationRepository, ApplicationRepository>();
        services.AddScoped<IJobSeekerRepository, JobSeekerRepository>();
        services.AddScoped<IJobSeekerPortfolioMediaRepository, JobSeekerPortfolioMediaRepository>();
        services.AddScoped<IPackageRepository, PackageRepository>();
        services.AddScoped<IPackagePurchaseRepository, PackagePurchaseRepository>();
        services.AddScoped<IRecruiterRepository, RecruiterRepository>();
        services.AddScoped<IUserAccountRepository, UserAccountRepository>();
        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<IAnalyticsRepository, AnalyticsRepository>();
        services.AddSingleton<IClock, SystemClock>();

        // Caching (Redis)
        var redisConnectionString = configuration["Redis:ConnectionString"]
            ?? configuration.GetConnectionString("Redis")
            ?? "localhost:6379,abortConnect=false";
        var redisInstanceName = configuration["Redis:InstanceName"] ?? "cjs:dev:";

        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = redisConnectionString;
            options.InstanceName = redisInstanceName;
        });

        services.AddSingleton<StackExchange.Redis.IConnectionMultiplexer>(_ =>
        {
            var configOptions = StackExchange.Redis.ConfigurationOptions.Parse(redisConnectionString);
            configOptions.AbortOnConnectFail = false;
            return StackExchange.Redis.ConnectionMultiplexer.Connect(configOptions);
        });

        services.AddSingleton<ICacheService, RedisCacheService>();

        // Integrations
        services.AddScoped<IPaymentGateway, PayOSPaymentGateway>();
        services.AddOptions<GeminiOptions>()
    .Bind(configuration.GetSection("Gemini"))
    .Validate(
        options =>
            !string.IsNullOrWhiteSpace(options.ApiKey)
            && !string.IsNullOrWhiteSpace(options.Model)
            && options.TimeoutSeconds > 0,
        "Gemini configuration is invalid.")
    .ValidateOnStart();

        services.AddHttpClient<IAIClient, GeminiAIClient>(
            (serviceProvider, client) =>
            {
                var settings = serviceProvider
                    .GetRequiredService<IOptions<GeminiOptions>>()
                    .Value;

                client.BaseAddress = new Uri(
                    "https://generativelanguage.googleapis.com/v1beta/");

                client.Timeout = TimeSpan.FromSeconds(
                    settings.TimeoutSeconds);
            });
        services.AddScoped<IEmailSender, ResendEmailSender>();
        services.AddScoped<IPushSender, FirebasePushSender>();
        services.AddScoped<IFileStorage, CloudinaryFileStorage>();
        services.AddScoped<ILocationService, GoogleMapsLocationService>();

        // Security
        services.AddSingleton<ITokenService, TokenService>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<IAuthSessionService, RedisAuthSessionService>();

        // Background Workers
        services.AddHostedService<AIScreeningWorker>();
        services.AddHostedService<AIModerationWorker>();
        services.AddHostedService<OfferExpirationWorker>();
        services.AddHostedService<JobExpirationWorker>();
        services.AddHostedService<NotificationOutboxWorker>();
        services.AddHostedService<DatabaseBackupWorker>();
        services.AddHostedService<AnalyticsAggregationWorker>();

        services.AddScoped<IPostRepository, PostRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<IModerationRepository, ModerationRepository>();
        services.AddScoped<ISystemLogRepository, SystemLogRepository>();
        services.AddScoped<IBackupRestoreHistoryRepository, BackupRestoreHistoryRepository>();
        return services;
    }
}
