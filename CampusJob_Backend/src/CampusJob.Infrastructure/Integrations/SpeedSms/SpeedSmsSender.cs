using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.Integrations.SpeedSms;

public class SpeedSmsSender : ISmsSender
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private readonly HttpClient _httpClient;
    private readonly SpeedSmsSettings _settings;
    private readonly ILogger<SpeedSmsSender> _logger;

    public SpeedSmsSender(
        HttpClient httpClient,
        IOptions<SpeedSmsSettings> settings,
        ILogger<SpeedSmsSender> logger)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task SendSmsAsync(
        string phoneNumber,
        string message,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_settings.AccessToken))
        {
            _logger.LogError("SpeedSMS AccessToken is not configured.");
            throw new AppException(ErrorCode.SmsSendingFailed);
        }

        var normalizedPhone = AuthValidationRules.NormalizeVietnamPhone(phoneNumber);
        if (string.IsNullOrWhiteSpace(normalizedPhone))
        {
            _logger.LogError("Invalid phone number provided for SpeedSMS: {Phone}", phoneNumber);
            throw new AppException(ErrorCode.SmsSendingFailed);
        }

        var baseUrl = string.IsNullOrWhiteSpace(_settings.BaseUrl)
            ? "https://api.speedsms.vn/index.php"
            : _settings.BaseUrl.TrimEnd('/');

        var endpoint = $"{baseUrl}/sms/send";

        var payload = new SpeedSmsSendRequest
        {
            To = new[] { normalizedPhone },
            Content = message,
            SmsType = _settings.SmsType,
            Type = _settings.SmsType,
            Sender = string.IsNullOrWhiteSpace(_settings.Sender) ? string.Empty : _settings.Sender.Trim()
        };

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            var credentials = $"{_settings.AccessToken.Trim()}:x";
            var authHeaderValue = Convert.ToBase64String(Encoding.ASCII.GetBytes(credentials));
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", authHeaderValue);
            request.Content = JsonContent.Create(payload, options: JsonOptions);

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError(
                    "❌ SpeedSMS HTTP request failed with status {StatusCode} for Phone: {Phone}",
                    (int)response.StatusCode,
                    normalizedPhone);
                throw new AppException(ErrorCode.SmsSendingFailed);
            }

            var result = await response.Content.ReadFromJsonAsync<SpeedSmsSendResponse>(JsonOptions, cancellationToken);
            if (result is null || !string.Equals(result.Status?.Trim(), "success", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogError(
                    "❌ SpeedSMS API returned error Status={Status} | Code={Code} | Message={Message} | Phone={Phone}",
                    result?.Status ?? "null",
                    result?.Code ?? "null",
                    result?.Message ?? "Unknown error",
                    normalizedPhone);
                throw new AppException(ErrorCode.SmsSendingFailed);
            }

            _logger.LogInformation(
                "📱 SpeedSMS sent successfully to {Phone} | SmsType: {SmsType} | Sender: {Sender} | TranId: {TranId}",
                normalizedPhone,
                payload.SmsType,
                payload.Sender,
                result.Data?.TranId);
        }
        catch (AppException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "❌ Exception occurred while sending SMS via SpeedSMS to {Phone}",
                normalizedPhone);
            throw new AppException(ErrorCode.SmsSendingFailed);
        }
    }

    public async Task SendOtpSmsAsync(
        string phoneNumber,
        string otpCode,
        OtpPurpose purpose,
        CancellationToken cancellationToken = default)
    {
        var cleanOtp = otpCode.Trim();
        var template = string.IsNullOrWhiteSpace(_settings.OtpTemplate)
            ? "Ma OTP cua ban la {P}"
            : _settings.OtpTemplate;

        var content = template
            .Replace("{P}", cleanOtp, StringComparison.OrdinalIgnoreCase)
            .Replace("{0}", cleanOtp, StringComparison.Ordinal);

        await SendSmsAsync(phoneNumber, content, cancellationToken);
    }

    private sealed class SpeedSmsSendRequest
    {
        [JsonPropertyName("to")]
        public string[] To { get; init; } = Array.Empty<string>();

        [JsonPropertyName("content")]
        public string Content { get; init; } = string.Empty;

        [JsonPropertyName("sms_type")]
        public int SmsType { get; init; } = 4;

        [JsonPropertyName("type")]
        public int Type { get; init; } = 4;

        [JsonPropertyName("sender")]
        public string Sender { get; init; } = string.Empty;
    }

    private sealed class SpeedSmsSendResponse
    {
        [JsonPropertyName("status")]
        public string? Status { get; init; }

        [JsonPropertyName("code")]
        public string? Code { get; init; }

        [JsonPropertyName("message")]
        public string? Message { get; init; }

        [JsonPropertyName("data")]
        public SpeedSmsData? Data { get; init; }

        [JsonPropertyName("invalidPhone")]
        public List<string>? InvalidPhone { get; init; }
    }

    private sealed class SpeedSmsData
    {
        [JsonPropertyName("tranId")]
        public object? TranId { get; init; }

        [JsonPropertyName("totalSMS")]
        public int TotalSms { get; init; }

        [JsonPropertyName("totalPrice")]
        public decimal TotalPrice { get; init; }

        [JsonPropertyName("invalidPhone")]
        public List<string>? InvalidPhone { get; init; }
    }
}
