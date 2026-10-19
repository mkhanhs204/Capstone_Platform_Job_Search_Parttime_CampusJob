using CampusJob.Application.Abstractions.Caching;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Caching;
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
        services.AddScoped<IPackageRepository, PackageRepository>();
        services.AddScoped<IPackagePurchaseRepository, PackagePurchaseRepository>();
        services.AddScoped<IRecruiterRepository, RecruiterRepository>();
        services.AddScoped<IUserAccountRepository, UserAccountRepository>();

        // Caching
        services.AddSingleton<ICacheService, RedisCacheService>();

        // Integrations
        services.AddScoped<IPaymentGateway, PayOSPaymentGateway>();
        services.AddScoped<IAIClient, GeminiAIClient>();
        services.AddScoped<IEmailSender, ResendEmailSender>();
        services.AddScoped<IPushSender, FirebasePushSender>();
        services.AddScoped<IFileStorage, CloudinaryFileStorage>();
        services.AddScoped<ILocationService, GoogleMapsLocationService>();

        // Security
        services.AddSingleton<TokenService>();
        services.AddScoped<CampusJob.Application.Abstractions.Security.IPasswordHasher, PasswordHasher>();

        // Background Workers
        services.AddHostedService<AIScreeningWorker>();
        services.AddHostedService<AIModerationWorker>();
        services.AddHostedService<OfferExpirationWorker>();
        services.AddHostedService<JobExpirationWorker>();
        services.AddHostedService<NotificationOutboxWorker>();
        services.AddHostedService<DatabaseBackupWorker>();

        services.AddScoped<IPostRepository, PostRepository>();
        return services;
    }
}
