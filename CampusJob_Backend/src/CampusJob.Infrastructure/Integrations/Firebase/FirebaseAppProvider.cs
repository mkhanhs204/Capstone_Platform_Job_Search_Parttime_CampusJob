using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.Integrations.Firebase;

public sealed class FirebaseAppProvider
{
    private static readonly object InitLock = new();
    private static int _missingConfigLogged;
    private readonly FirebaseOptions _options;
    private readonly ILogger<FirebaseAppProvider> _logger;

    public FirebaseAppProvider(
        IOptions<FirebaseOptions> options,
        ILogger<FirebaseAppProvider> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public FirebaseApp? GetOrCreateApp()
    {
        if (!_options.Enabled)
            return null;

        if (FirebaseApp.DefaultInstance is not null)
            return FirebaseApp.DefaultInstance;

        var credentialsPath = ResolveCredentialsPath();
        if (string.IsNullOrWhiteSpace(credentialsPath) || !File.Exists(credentialsPath))
        {
            if (Interlocked.Exchange(ref _missingConfigLogged, 1) == 0)
            {
                _logger.LogInformation(
                    "Firebase service account file not found at '{Path}'. Firebase services are running in fallback mode until configured.",
                    credentialsPath ?? _options.CredentialsPath);
            }
            return null;
        }

        lock (InitLock)
        {
            if (FirebaseApp.DefaultInstance is null)
            {
                var credential = CredentialFactory.FromFile<ServiceAccountCredential>(credentialsPath).ToGoogleCredential();
                FirebaseApp.Create(new AppOptions
                {
                    Credential = credential
                });
                _logger.LogInformation("FirebaseApp initialized successfully from '{Path}'.", credentialsPath);
            }
        }

        return FirebaseApp.DefaultInstance;
    }

    public string? ResolveCredentialsPath()
    {
        var fromEnv = Environment.GetEnvironmentVariable("FIREBASE_CREDENTIALS_PATH")
            ?? Environment.GetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS");
        if (!string.IsNullOrWhiteSpace(fromEnv))
            return fromEnv;

        if (string.IsNullOrWhiteSpace(_options.CredentialsPath))
            return null;

        if (Path.IsPathFullyQualified(_options.CredentialsPath))
            return _options.CredentialsPath;

        var current = new DirectoryInfo(Directory.GetCurrentDirectory());
        for (var depth = 0; depth < 5 && current is not null; depth++)
        {
            var direct = Path.GetFullPath(Path.Combine(current.FullName, _options.CredentialsPath));
            if (File.Exists(direct))
                return direct;

            var apiLocal = Path.GetFullPath(Path.Combine(current.FullName, "src", "CampusJob.API", _options.CredentialsPath));
            if (File.Exists(apiLocal))
                return apiLocal;

            current = current.Parent;
        }

        var baseDir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var depth = 0; depth < 6 && baseDir is not null; depth++)
        {
            var candidate = Path.GetFullPath(Path.Combine(baseDir.FullName, _options.CredentialsPath));
            if (File.Exists(candidate))
                return candidate;
            baseDir = baseDir.Parent;
        }

        return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), _options.CredentialsPath));
    }
}
