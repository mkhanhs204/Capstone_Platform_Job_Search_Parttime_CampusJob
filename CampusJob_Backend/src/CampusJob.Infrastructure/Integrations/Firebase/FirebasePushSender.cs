using CampusJob.Application.Abstractions.ExternalServices;
using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.Integrations.Firebase;

public class FirebasePushSender : IPushSender
{
    private static readonly object InitLock = new();
    private static int _missingConfigLogged;
    private readonly FirebaseOptions _options;
    private readonly ILogger<FirebasePushSender> _logger;

    public FirebasePushSender(
        IOptions<FirebaseOptions> options,
        ILogger<FirebasePushSender> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendPushNotificationAsync(
        string deviceToken,
        string title,
        string body,
        IDictionary<string, string>? data = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(deviceToken)) return;
        await SendMulticastAsync([deviceToken], title, body, data, cancellationToken);
    }

    public async Task<PushBatchResult> SendMulticastAsync(
        IReadOnlyList<string> deviceTokens,
        string title,
        string body,
        IDictionary<string, string>? data = null,
        CancellationToken cancellationToken = default)
    {
        var tokens = deviceTokens
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (tokens.Count == 0)
            return PushBatchResult.Empty;

        var messaging = EnsureFirebaseMessaging();
        if (messaging is null)
            return PushBatchResult.NotConfigured;

        var payloadData = data is null
            ? new Dictionary<string, string>()
            : new Dictionary<string, string>(data);

        var successCount = 0;
        var failureCount = 0;
        var invalidTokens = new List<string>();

        // FCM multicast supports up to 500 tokens per batch.
        const int maxBatchSize = 500;
        for (var offset = 0; offset < tokens.Count; offset += maxBatchSize)
        {
            var chunk = tokens.Skip(offset).Take(maxBatchSize).ToList();
            var message = new MulticastMessage
            {
#pragma warning disable CS0618
                Tokens = chunk,
#pragma warning restore CS0618
                Notification = new Notification
                {
                    Title = title,
                    Body = body
                },
                Data = payloadData,
                Android = new AndroidConfig
                {
                    Priority = Priority.High,
                    Notification = new AndroidNotification
                    {
                        ChannelId = string.IsNullOrWhiteSpace(_options.AndroidChannelId)
                            ? "high_match_job_alerts"
                            : _options.AndroidChannelId,
                        Sound = "default"
                    }
                },
                Apns = new ApnsConfig
                {
                    Headers = new Dictionary<string, string>
                    {
                        ["apns-priority"] = "10"
                    },
                    Aps = new Aps
                    {
                        Sound = "default",
                        ContentAvailable = true
                    }
                }
            };

            var response = await messaging.SendEachForMulticastAsync(message, cancellationToken);
            successCount += response.SuccessCount;
            failureCount += response.FailureCount;

            for (var i = 0; i < response.Responses.Count && i < chunk.Count; i++)
            {
                var item = response.Responses[i];
                if (item.IsSuccess) continue;

                var code = item.Exception?.MessagingErrorCode;
                if (code is MessagingErrorCode.Unregistered or MessagingErrorCode.InvalidArgument or MessagingErrorCode.SenderIdMismatch)
                {
                    invalidTokens.Add(chunk[i]);
                }
                else
                {
                    _logger.LogWarning(
                        "FCM push failed for token index {Index} with code {Code}: {Message}",
                        offset + i, code, item.Exception?.Message);
                }
            }
        }

        return new PushBatchResult(successCount, failureCount, invalidTokens, false);
    }

    private FirebaseMessaging? EnsureFirebaseMessaging()
    {
        if (!_options.Enabled)
            return null;

        if (FirebaseApp.DefaultInstance is not null)
            return FirebaseMessaging.DefaultInstance;

        var credentialsPath = ResolveCredentialsPath();
        if (string.IsNullOrWhiteSpace(credentialsPath) || !File.Exists(credentialsPath))
        {
            if (Interlocked.Exchange(ref _missingConfigLogged, 1) == 0)
            {
                _logger.LogInformation(
                    "Firebase service account file not found at '{Path}'. FCM push is running in graceful fallback mode until configured.",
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

        return FirebaseMessaging.DefaultInstance;
    }

    private string? ResolveCredentialsPath()
    {
        var fromEnv = Environment.GetEnvironmentVariable("FIREBASE_CREDENTIALS_PATH")
            ?? Environment.GetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS");
        if (!string.IsNullOrWhiteSpace(fromEnv))
            return fromEnv;

        if (string.IsNullOrWhiteSpace(_options.CredentialsPath))
            return null;

        if (Path.IsPathFullyQualified(_options.CredentialsPath))
            return _options.CredentialsPath;

        // Tìm ở thư mục hiện tại và leo ngược tối đa 4 cấp thư mục cha
        // (hỗ trợ chạy từ repo root CampusJob_Backend, src/CampusJob.API, hoặc bin/Debug/net8.0)
        var current = new DirectoryInfo(Directory.GetCurrentDirectory());
        for (var depth = 0; depth < 5 && current is not null; depth++)
        {
            var candidate = Path.GetFullPath(Path.Combine(current.FullName, _options.CredentialsPath));
            if (File.Exists(candidate))
                return candidate;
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
