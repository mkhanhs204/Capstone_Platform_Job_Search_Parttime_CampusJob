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
using CampusJob.Infrastructure.Integrations.PayOS;
using CampusJob.Infrastructure.Integrations.Resend;
using CampusJob.Infrastructure.Integrations.TrackAsia;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using CampusJob.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ResendSdk = global::Resend;
using Microsoft.Extensions.Logging;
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
        services.AddScoped<IJobSeekerCvRepository, JobSeekerCvRepository>();
        services.AddScoped<IJobSeekerPortfolioMediaRepository, JobSeekerPortfolioMediaRepository>();
        services.AddScoped<IJobSeekerSkillRepository, JobSeekerSkillRepository>();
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

        // Integrations - Resend Email
        services.AddOptions();
        services.Configure<ResendSettings>(options =>
        {
            options.ApiKey = configuration["Resend:ApiKey"] ?? string.Empty;
            options.FromEmail = configuration["Resend:FromEmail"] ?? "noreply@unihire.online";
            options.FromName = configuration["Resend:FromName"] ?? "CampusJob";
        });
        services.AddHttpClient<ResendSdk.ResendClient>();
        services.Configure<ResendSdk.ResendClientOptions>(options =>
        {
            options.ApiToken = configuration["Resend:ApiKey"] ?? string.Empty;
        });
        services.AddTransient<ResendSdk.IResend, ResendSdk.ResendClient>();
        services.AddScoped<IEmailSender, ResendEmailSender>();

        // Integrations - PayOS Payment Gateway
        var payosClientId = configuration["PayOS:ClientId"] ?? configuration["PAYOS_CLIENT_ID"] ?? string.Empty;
        var payosApiKey = configuration["PayOS:ApiKey"] ?? configuration["PAYOS_API_KEY"] ?? string.Empty;
        var payosChecksumKey = configuration["PayOS:ChecksumKey"] ?? configuration["PAYOS_CHECKSUM_KEY"] ?? string.Empty;

        services.AddSingleton(new global::PayOS.PayOSClient(new global::PayOS.PayOSOptions
        {
            ClientId = payosClientId,
            ApiKey = payosApiKey,
            ChecksumKey = payosChecksumKey
        }));
        services.AddScoped<IPaymentGateway, PayOSPaymentGateway>();

        // Other Integrations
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
        services.AddScoped<IAIClient, GeminiAIClient>();
        services.AddScoped<IPushSender, FirebasePushSender>();
        services.AddScoped<IFileStorage>(_ => new CloudinaryFileStorage(configuration));
        services.Configure<CloudinaryCvStorageOptions>(configuration.GetSection(CloudinaryCvStorageOptions.SectionName));
        services.AddHttpClient("ProtectedCv", client => client.Timeout = TimeSpan.FromSeconds(60));
        services.AddScoped<IProtectedDocumentStorage>(provider => new CloudinaryProtectedDocumentStorage(
            provider.GetRequiredService<IOptions<CloudinaryCvStorageOptions>>(), provider.GetRequiredService<IClock>(),
            provider.GetRequiredService<IHttpClientFactory>().CreateClient("ProtectedCv"),
            provider.GetRequiredService<ILogger<CloudinaryProtectedDocumentStorage>>()));

        // TrackAsia Maps & Geocoding v2 Integration (New Administrative Boundaries 34 Provinces)
        services.Configure<TrackAsiaSettings>(configuration.GetSection(TrackAsiaSettings.SectionName));
        services.AddHttpClient<ILocationService, TrackAsiaLocationService>((serviceProvider, client) =>
        {
            var settings = serviceProvider.GetRequiredService<IOptions<TrackAsiaSettings>>().Value;
            client.Timeout = TimeSpan.FromSeconds(settings.TimeoutSeconds > 0 ? settings.TimeoutSeconds : 15);
        });

        // eKYC AI Microservice Integration & CCCD Cryptographic Security
        services.Configure<CampusJob.Infrastructure.Integrations.Ekyc.EkycSettings>(configuration.GetSection("Ekyc"));
        services.AddHttpClient<IEkycService, CampusJob.Infrastructure.Integrations.Ekyc.EkycService>();
        services.AddSingleton<ICccdSecurityService, CccdSecurityService>();

        // Security
        services.AddSingleton<ITokenService, TokenService>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<IAuthSessionService, RedisAuthSessionService>();
        services.AddScoped<IAIModerationPolicyRepository, AIModerationPolicyRepository>();

        // Background Workers
        services.AddHostedService<AIScreeningWorker>();
        services.AddHostedService<AIModerationWorker>();
        services.AddHostedService<OfferExpirationWorker>();
        services.AddHostedService<JobExpirationWorker>();
        services.AddHostedService<PaymentExpirationWorker>();
        services.AddHostedService<NotificationOutboxWorker>();
        services.AddHostedService<DatabaseBackupWorker>();
        services.AddHostedService<AnalyticsAggregationWorker>();

        services.AddScoped<IPostRepository, PostRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<IModerationRepository, ModerationRepository>();
        services.AddScoped<ISystemLogRepository, SystemLogRepository>();
        services.AddScoped<IBackupRestoreHistoryRepository, BackupRestoreHistoryRepository>();
        services.AddScoped<ISavedJobRepository, SavedJobRepository>();
        return services;
    }
}
