using CampusJob.Application.Features.Jobs.Commands.RecalculateFeaturedScores;
using CampusJob.Application.Abstractions.Caching;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Infrastructure.BackgroundJobs;
using CampusJob.Infrastructure.Backup;
using CampusJob.Infrastructure.Restore;
using CampusJob.Infrastructure.Caching;
using CampusJob.Infrastructure.Common;
using CampusJob.Infrastructure.Integrations.Cloudinary;
using CampusJob.Infrastructure.Integrations.Firebase;
using CampusJob.Infrastructure.Integrations.Gemini;
using CampusJob.Infrastructure.Integrations.PayOS;
using CampusJob.Infrastructure.Integrations.Resend;
using CampusJob.Infrastructure.Integrations.Smtp;
using CampusJob.Infrastructure.Integrations.SpeedSms;
using CampusJob.Infrastructure.Integrations;
using CampusJob.Infrastructure.Integrations.TomTom;
using CampusJob.Infrastructure.Integrations.TrackAsia;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using CampusJob.Infrastructure.Persistence.Transactions;
using CampusJob.Infrastructure.Security;
using CampusJob.Infrastructure.Logging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ResendSdk = global::Resend;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;
using CampusJob.Infrastructure.Integrations.Google;
namespace CampusJob.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // Persistence
        var connectionString = configuration.GetConnectionString("MyCnn")
            ?? configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Database connection string 'MyCnn' or 'DefaultConnection' is not configured.");

        services.AddDbContext<CampusJobDbContext>((serviceProvider, options) =>
        {
            options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 21)), mysql => mysql.UseNetTopologySuite());
            options.AddInterceptors(new UtcSessionTimeZoneInterceptor(), new AuditTransactionInterceptor());
        });
        services.AddSingleton<ISystemAudit, SystemAudit>();

        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<IJobRepository, JobRepository>();
        services.AddScoped<IJobDiscoveryReadRepository, JobDiscoveryReadRepository>();
        services.AddScoped<IAdminAreaResolver, AdminAreaResolver>();
        services.AddScoped<IJobLocationAuditService, JobLocationAuditService>();
        services.AddScoped<IShiftRepository, ShiftRepository>();
        services.AddScoped<IApplicationRepository, ApplicationRepository>();
        services.AddScoped<IShiftPairRepository, ShiftPairRepository>();
        services.AddScoped<ICandidateScoringSettingsRepository, CandidateScoringSettingsRepository>();
        services.AddScoped<IJobSeekerRepository, JobSeekerRepository>();
        services.AddScoped<IJobSeekerWorkExperienceRepository, JobSeekerWorkExperienceRepository>();
        services.AddScoped<IWorkExperienceEvidenceRepository, WorkExperienceEvidenceRepository>();
        services.AddScoped<IJobSeekerCvRepository, JobSeekerCvRepository>();
        services.AddScoped<IJobSeekerPortfolioMediaRepository, JobSeekerPortfolioMediaRepository>();
        services.AddScoped<IJobSeekerSkillRepository, JobSeekerSkillRepository>();
        services.AddScoped<IPackageRepository, PackageRepository>();
        services.AddScoped<IPackagePurchaseRepository, PackagePurchaseRepository>();
        services.AddScoped<IRecruiterRepository, RecruiterRepository>();
        services.AddScoped<IRecruiterVerificationRepository, RecruiterVerificationRepository>();
        services.AddHttpClient<CloudinaryRecruiterVerificationDocumentStorage>();
        services.AddScoped<IRecruiterVerificationDocumentStorage>(provider => provider.GetRequiredService<CloudinaryRecruiterVerificationDocumentStorage>());
        services.AddScoped<IUserAccountRepository, UserAccountRepository>();
        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<IAnalyticsRepository, AnalyticsRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<INotificationBroadcastRepository, NotificationRepository>();
        services.AddScoped<INotificationOutboxRepository, NotificationOutboxRepository>();
        services.AddScoped<IUserDeviceTokenRepository, UserDeviceTokenRepository>();
        services.AddScoped<IModerationNotificationService, ModerationNotificationService>();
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

        // Integrations - Resend / Gmail SMTP Email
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
        services.Configure<SmtpSettings>(configuration.GetSection(SmtpSettings.SectionName));
        var smtpEnabled = bool.TryParse(configuration["Smtp:Enabled"], out var isSmtpEnabled) && isSmtpEnabled;
        if (smtpEnabled)
        {
            services.AddScoped<IEmailSender, SmtpEmailSender>();
        }
        else
        {
            services.AddScoped<IEmailSender, ResendEmailSender>();
        }

        // Integrations - SpeedSMS OTP
        services.Configure<SpeedSmsSettings>(configuration.GetSection(SpeedSmsSettings.SectionName));
        services.AddHttpClient<ISmsSender, SpeedSmsSender>((serviceProvider, client) =>
        {
            var settings = serviceProvider.GetRequiredService<IOptions<SpeedSmsSettings>>().Value;
            client.Timeout = TimeSpan.FromSeconds(settings.TimeoutSeconds > 0 ? settings.TimeoutSeconds : 15);
        });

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
        services.AddOptions<GeminiOptions>()
            .Bind(configuration.GetSection("Gemini"))
            .PostConfigure(options =>
            {
                options.ApiKey = options.ApiKey?.Trim() ?? string.Empty;
                options.Model = options.Model?.Trim() ?? string.Empty;
            })
            .Validate(
                options =>
                    !string.IsNullOrWhiteSpace(options.ApiKey)
                    && !options.ApiKey.Any(character => char.IsWhiteSpace(character) || char.IsControl(character))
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

        services.AddHttpClient<IModerationImageFetcher, HttpModerationImageFetcher>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            AllowAutoRedirect = false,
        });

        services.AddHttpClient<ICandidateEvaluationClient, GeminiCandidateEvaluationClient>(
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

        services.Configure<FirebaseOptions>(configuration.GetSection(FirebaseOptions.SectionName));
        services.AddSingleton<FirebaseAppProvider>();
        services.AddScoped<IPushSender, FirebasePushSender>();
        services.AddScoped<IFileStorage>(_ => new CloudinaryFileStorage(configuration));
        services.Configure<CloudinaryCvStorageOptions>(configuration.GetSection(CloudinaryCvStorageOptions.SectionName));
        services.AddHttpClient<CloudinaryWorkExperienceEvidenceStorage>();
        services.AddScoped<IWorkExperienceEvidenceStorage>(provider => provider.GetRequiredService<CloudinaryWorkExperienceEvidenceStorage>());
        services.AddHostedService<WorkExperienceEvidenceCleanupWorker>();
        services.AddHttpClient("ProtectedCv", client => client.Timeout = TimeSpan.FromSeconds(60));
        services.AddScoped<IProtectedDocumentStorage>(provider => new CloudinaryProtectedDocumentStorage(
            provider.GetRequiredService<IOptions<CloudinaryCvStorageOptions>>(), provider.GetRequiredService<IClock>(),
            provider.GetRequiredService<IHttpClientFactory>().CreateClient("ProtectedCv"),
            provider.GetRequiredService<ILogger<CloudinaryProtectedDocumentStorage>>()));
        services.AddSingleton<IPdfTextExtractor, CampusJob.Infrastructure.Integrations.Documents.PdfPigTextExtractor>();
        services.AddHttpClient<ICandidateDocumentReader, CloudinaryCandidateDocumentReader>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(35);
        })
            // Private CV URLs contain temporary access signatures in their query string.
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = false
            });
        // TrackAsia Maps & Geocoding v2 Integration (New Administrative Boundaries 34 Provinces)
        services.Configure<TrackAsiaSettings>(configuration.GetSection(TrackAsiaSettings.SectionName));
        services.AddHttpClient<ILocationService, TrackAsiaLocationService>((serviceProvider, client) =>
        {
            var settings = serviceProvider.GetRequiredService<IOptions<TrackAsiaSettings>>().Value;
            client.Timeout = TimeSpan.FromSeconds(settings.TimeoutSeconds > 0 ? settings.TimeoutSeconds : 15);
        });
        services.AddHttpClient<IRouteEstimateProvider, TrackAsiaRouteProvider>((serviceProvider, client) =>
        {
            var settings = serviceProvider.GetRequiredService<IOptions<TrackAsiaSettings>>().Value;
            client.Timeout = TimeSpan.FromSeconds(settings.RouteTimeoutSeconds > 0 ? settings.RouteTimeoutSeconds : 10);
        })
            // Không log URL Distance Matrix vì chứa tọa độ xuất phát cá nhân và khóa API.
            .RemoveAllLoggers();

        // Đường đi một chặng: TomTom dự báo theo giờ, TrackAsia Directions làm dự phòng.
        services.Configure<TomTomSettings>(configuration.GetSection(TomTomSettings.SectionName));
        services.AddSingleton<ITomTomDailyBudget, RedisTomTomDailyBudget>();
        services.AddSingleton<TomTomPacer>();
        // URL của cả hai dịch vụ chứa khóa API và tọa độ cá nhân nên tắt log HTTP.
        services.AddHttpClient<TomTomRouteProvider>().RemoveAllLoggers();
        services.AddHttpClient<TrackAsiaDirectionsProvider>((serviceProvider, client) =>
        {
            var settings = serviceProvider.GetRequiredService<IOptions<TrackAsiaSettings>>().Value;
            client.Timeout = TimeSpan.FromSeconds(settings.RouteTimeoutSeconds > 0 ? settings.RouteTimeoutSeconds : 10);
        }).RemoveAllLoggers();
        services.AddScoped<ITrafficRouteProvider>(serviceProvider => new FallbackTrafficRouteProvider(
            serviceProvider.GetRequiredService<TomTomRouteProvider>(),
            serviceProvider.GetRequiredService<TrackAsiaDirectionsProvider>()));

        // CCCD Cryptographic Security (HMAC-SHA256 Hash + AES-256-GCM Encryption)
        services.Configure<CccdSecurityOptions>(configuration.GetSection(CccdSecurityOptions.SectionName));
        services.AddSingleton<ICccdSecurityService, CccdSecurityService>();

        // Security
        services.AddSingleton<ITokenService, TokenService>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<IAuthSessionService, RedisAuthSessionService>();
        services.AddSingleton<IAnomalySpamTracker, RedisAnomalySpamTracker>();
        services.AddScoped<IAIModerationPolicyRepository, AIModerationPolicyRepository>();
        services.AddScoped<IContentModerationPolicyRepository, ContentModerationPolicyRepository>();

        services.AddOptions<GoogleAuthOptions>()
                                        .Bind(configuration.GetSection(GoogleAuthOptions.SectionName))
                                        .Validate(
                                        options => !string.IsNullOrWhiteSpace(options.ClientId)
                                        &&options.ClientId.EndsWith(
                                         ".apps.googleusercontent.com",
                                             StringComparison.Ordinal
                                            )&& options.TimeoutSeconds > 0 && options.TimeoutSeconds <= 60, "Google authentication configuration is invalid.")
                                              .ValidateOnStart();
        services.AddScoped<IGoogleTokenVerifier, GoogleTokenVerifier>();
        services.AddScoped<IGoogleSignInTicketStore, RedisGoogleSignInTicketStore>();
        services.AddScoped<IGoogleAccountRepository, GoogleAccountRepository>();

        // Background Workers
        services.AddOptions<OfferExpirationOptions>()
            .Bind(configuration.GetSection(OfferExpirationOptions.SectionName))
            .Validate(options => options.BatchSize is >= 1 and <= 500,
                "OfferExpiration:BatchSize must be between 1 and 500.")
            .ValidateOnStart();

        services.AddOptions<OfferReminderOptions>()
            .Bind(configuration.GetSection(OfferReminderOptions.SectionName))
            .Validate(options => options.BatchSize is >= 1 and <= 500,
                "OfferReminder:BatchSize must be between 1 and 500.")
            .ValidateOnStart();

        services.AddOptions<ApplicationAutoCompletionOptions>()
            .Bind(configuration.GetSection(ApplicationAutoCompletionOptions.SectionName))
            .Validate(options => options.BatchSize is >= 1 and <= 500,
                "ApplicationAutoCompletion:BatchSize must be between 1 and 500.")
            .ValidateOnStart();

        services.AddOptions<BackupOption>()
            .Bind(configuration.GetSection("Backup"))
            .PostConfigure(x =>
            {
                if (!string.IsNullOrWhiteSpace(x.MySqlDumpPath) && TryFindExecutable(x.MySqlDumpPath, out var resolvedDump))
                    x.MySqlDumpPath = resolvedDump;

                if (!string.IsNullOrWhiteSpace(x.CredentialsFile))
                    x.CredentialsFile = ResolvePath(x.CredentialsFile);

                if (!string.IsNullOrWhiteSpace(x.StorageDirectory))
                    x.StorageDirectory = ResolvePath(x.StorageDirectory);
            })
            .Validate(x => !x.Enabled ||
                (Path.IsPathFullyQualified(x.MySqlDumpPath) && File.Exists(x.MySqlDumpPath)),
                "Backup:MySqlDumpPath must point to mysqldump.")
            .Validate(x => !x.Enabled ||
                (Path.IsPathFullyQualified(x.CredentialsFile) && File.Exists(x.CredentialsFile)),
                "Backup:CredentialsFile must point to a readable MySQL option file.")
            .Validate(x => !x.Enabled || Regex.IsMatch(x.DatabaseName, "^[A-Za-z0-9_]{1,64}$"),
                "Backup:DatabaseName must contain 1..64 letters, digits or underscores.")
            .Validate(x => !x.Enabled || Path.IsPathFullyQualified(x.StorageDirectory),
                "Backup:StorageDirectory must be an absolute path.")
            .Validate(x => !x.Enabled ||
                (x.TimeoutMinutes is >= 1 and <= 120 &&
                 x.LeaseMinutes >= x.TimeoutMinutes + 5 && x.LeaseMinutes <= 180),
                "Backup timeout must be 1..120 minutes; lease must exceed it by at least 5 minutes and be <=180.")
            .Validate(x => !x.Enabled || x.DailyHourVietnam is >= 0 and <= 23,
                "Backup:DailyHourVietnam must be 0..23.")
            .ValidateOnStart();
        services.AddScoped<IDatabaseBackupEngine, MySqlDatabaseBackupEngine>();

        services.AddOptions<RestoreOption>()
            .Bind(configuration.GetSection("Restore"))
            .PostConfigure(x =>
            {
                if (!string.IsNullOrWhiteSpace(x.MySqlClientPath) && TryFindExecutable(x.MySqlClientPath, out var resolvedClient))
                    x.MySqlClientPath = resolvedClient;

                if (!string.IsNullOrWhiteSpace(x.CredentialsFile))
                    x.CredentialsFile = ResolvePath(x.CredentialsFile);

                if (!string.IsNullOrWhiteSpace(x.BackupDirectory))
                    x.BackupDirectory = ResolvePath(x.BackupDirectory);
            })
            .Validate(x => !x.Enabled ||
                (Path.IsPathFullyQualified(x.MySqlClientPath) && File.Exists(x.MySqlClientPath)),
                "Restore:MySqlClientPath must point to mysql.")
            .Validate(x => !x.Enabled ||
                (Path.IsPathFullyQualified(x.CredentialsFile) && File.Exists(x.CredentialsFile)),
                "Restore:CredentialsFile must point to a MySQL option file.")
            .Validate(x => !x.Enabled ||
                (Path.IsPathFullyQualified(x.BackupDirectory) && Directory.Exists(x.BackupDirectory)),
                "Restore:BackupDirectory must point to the backup directory.")
            .Validate(x => !x.Enabled || x.TimeoutMinutes is >= 1 and <= 180,
                "Restore:TimeoutMinutes must be between 1 and 180.")
            .ValidateOnStart();
        services.AddScoped<IDatabaseRestoreEngine, MySqlDatabaseRestoreEngine>();

        services.AddOptions<UnverifiedAccountPrunerOptions>()
            .Bind(configuration.GetSection(UnverifiedAccountPrunerOptions.SectionName));

        services.AddOptions<ExpiredTokenSweeperOptions>()
            .Bind(configuration.GetSection(ExpiredTokenSweeperOptions.SectionName));

        services.AddOptions<AnomalySpamDetectionOptions>()
            .Bind(configuration.GetSection(AnomalySpamDetectionOptions.SectionName));

        services.AddOptions<NotificationOutboxOptions>()
            .Bind(configuration.GetSection(NotificationOutboxOptions.SectionName))
            .Validate(options => options.BatchSize is >= 1 and <= 500,
                "NotificationOutbox:BatchSize must be between 1 and 500.")
            .ValidateOnStart();

        services.AddHostedService<AIScreeningWorker>();
        services.AddHostedService<AIModerationWorker>();
        services.AddHostedService<OfferExpirationWorker>();
        services.AddHostedService<OfferReminderWorker>();
        services.AddHostedService<PairOutcomeWorker>();
        services.Configure<FeaturedJobScoringOptions>(configuration.GetSection(FeaturedJobScoringOptions.SectionName));
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<FeaturedJobScoringOptions>>().Value);
        services.AddHostedService<JobExpirationWorker>();
        services.AddHostedService<FeaturedJobScoringWorker>();
        services.AddHostedService<PaymentExpirationWorker>();
        services.AddHostedService<NotificationOutboxWorker>();
        services.AddOptions<NotificationOutboxOptions>()
            .Bind(configuration.GetSection(NotificationOutboxOptions.SectionName))
            .Validate(options => options.IsValid(), "NotificationOutbox timing/batch configuration is invalid.")
            .ValidateOnStart();
        services.AddHostedService<DatabaseBackupWorker>();
        services.AddHostedService<DatabaseRestoreWorker>();
        services.AddHostedService<AnalyticsAggregationWorker>();
        services.Configure<HighMatchAlertOptions>(configuration.GetSection(HighMatchAlertOptions.SectionName));
        services.AddHostedService<HighMatchAlertScannerWorker>();
        services.AddHostedService<UnverifiedAccountPrunerWorker>();
        services.AddHostedService<ExpiredTokenSweeperWorker>();
        services.AddHostedService<AnomalySpamDetectionWorker>();

        services.AddScoped<IPostRepository, PostRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<IModerationRepository, ModerationRepository>();
        services.AddScoped<IJobModerationDecisionRepository, JobModerationDecisionRepository>();
        services.AddScoped<ISystemLogRepository, SystemLogRepository>();
        services.AddScoped<IBackupRestoreHistoryRepository, BackupRestoreHistoryRepository>();
        services.AddScoped<ISavedJobRepository, SavedJobRepository>();
        services.AddScoped<IGoogleLoginChallengeService,RedisGoogleLoginChallengeService>();
        return services;
    }

    private static string ResolvePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return path;
        if (Path.IsPathFullyQualified(path)) return path;

        // 1. Check relative to current working directory
        var fromCurrent = Path.GetFullPath(path);
        if (File.Exists(fromCurrent) || Directory.Exists(fromCurrent))
            return fromCurrent;

        // 2. Check relative to AppContext.BaseDirectory
        var fromBase = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, path));
        if (File.Exists(fromBase) || Directory.Exists(fromBase))
            return fromBase;

        // 3. Search up parent directories to solution/backend root
        try
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                var candidate = Path.Combine(dir.FullName, path);
                if (File.Exists(candidate) || Directory.Exists(candidate))
                    return Path.GetFullPath(candidate);
                dir = dir.Parent;
            }
        }
        catch { }

        return fromCurrent;
    }

    private static bool TryFindExecutable(string nameOrPath, out string resolvedPath)
    {
        resolvedPath = nameOrPath;
        if (string.IsNullOrWhiteSpace(nameOrPath)) return false;

        if (File.Exists(nameOrPath))
        {
            resolvedPath = Path.GetFullPath(nameOrPath);
            return true;
        }

        var resolvedFromRelative = ResolvePath(nameOrPath);
        if (File.Exists(resolvedFromRelative))
        {
            resolvedPath = resolvedFromRelative;
            return true;
        }

        var ext = OperatingSystem.IsWindows() ? ".exe" : string.Empty;
        var nameWithExt = nameOrPath.EndsWith(ext, StringComparison.OrdinalIgnoreCase) ? nameOrPath : nameOrPath + ext;

        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(pathEnv))
        {
            foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    var candidate = Path.Combine(dir, nameWithExt);
                    if (File.Exists(candidate))
                    {
                        resolvedPath = candidate;
                        return true;
                    }
                }
                catch { }
            }
        }

        if (OperatingSystem.IsWindows())
        {
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var mysqlDir = Path.Combine(programFiles, "MySQL");
            if (Directory.Exists(mysqlDir))
            {
                try
                {
                    var match = Directory.GetFiles(mysqlDir, nameWithExt, SearchOption.AllDirectories).FirstOrDefault();
                    if (match != null)
                    {
                        resolvedPath = match;
                        return true;
                    }
                }
                catch { }
            }
        }
        else
        {
            foreach (var candidate in new[] { $"/usr/bin/{nameOrPath}", $"/usr/local/bin/{nameOrPath}", $"/bin/{nameOrPath}" })
            {
                if (File.Exists(candidate))
                {
                    resolvedPath = candidate;
                    return true;
                }
            }
        }

        return false;
    }
}
