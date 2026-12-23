using CampusJob.Application.Abstractions.ExternalServices;
using FirebaseAdmin.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.Integrations.Firebase;

public class FirebasePushSender : IPushSender
{
    private readonly FirebaseOptions _options;
    private readonly ILogger<FirebasePushSender> _logger;
    private readonly FirebaseAppProvider _appProvider;

    public FirebasePushSender(
        IOptions<FirebaseOptions> options,
        ILogger<FirebasePushSender> logger)
        : this(options, logger, new FirebaseAppProvider(options, NullLogger<FirebaseAppProvider>.Instance))
    {
    }

    [ActivatorUtilitiesConstructor]
    public FirebasePushSender(
        IOptions<FirebaseOptions> options,
        ILogger<FirebasePushSender> logger,
        FirebaseAppProvider appProvider)
    {
        _options = options.Value;
        _logger = logger;
        _appProvider = appProvider;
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
        var acceptedTokens = new List<string>();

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
                        Sound = "default",
                        EventTimestamp = DateTime.UtcNow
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
                if (item.IsSuccess)
                {
                    acceptedTokens.Add(chunk[i]);
                    continue;
                }

                var code = item.Exception?.MessagingErrorCode;
                if (code is MessagingErrorCode.Unregistered)
                {
                    invalidTokens.Add(chunk[i]);
                }
                else
                {
                    _logger.LogWarning(
                        "FCM push failed for token index {Index} with code {Code}",
                        offset + i, code);
                }
            }
        }

        return new PushBatchResult(successCount, failureCount, invalidTokens) { AcceptedTokens = acceptedTokens };
    }

    private FirebaseMessaging? EnsureFirebaseMessaging()
    {
        var app = _appProvider.GetOrCreateApp();
        return app is null ? null : FirebaseMessaging.GetMessaging(app);
    }
}
