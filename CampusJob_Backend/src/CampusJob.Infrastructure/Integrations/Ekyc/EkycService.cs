using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using CampusJob.Application.Abstractions.ExternalServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.Integrations.Ekyc;

public class EkycService : IEkycService
{
    private readonly HttpClient _httpClient;
    private readonly EkycSettings _settings;
    private readonly ILogger<EkycService> _logger;
    private readonly JsonSerializerOptions _jsonOptions;

    public EkycService(
        HttpClient httpClient,
        IOptions<EkycSettings> settings,
        ILogger<EkycService> logger)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _logger = logger;
        
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        if (_httpClient.BaseAddress == null && !string.IsNullOrWhiteSpace(_settings.BaseUrl))
        {
            _httpClient.BaseAddress = new Uri(_settings.BaseUrl);
        }
        _httpClient.Timeout = TimeSpan.FromSeconds(_settings.TimeoutSeconds > 0 ? _settings.TimeoutSeconds : 60);
    }

    public async Task<EkycVerificationResult> VerifyIdentityAsync(
        Stream cardImageStream,
        string cardImageFileName,
        Stream selfieImageStream,
        string selfieImageFileName,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var content = new MultipartFormDataContent();
            
            var cardStreamContent = new StreamContent(cardImageStream);
            cardStreamContent.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            content.Add(cardStreamContent, "card_image", cardImageFileName);

            var selfieStreamContent = new StreamContent(selfieImageStream);
            selfieStreamContent.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            content.Add(selfieStreamContent, "selfie_image", selfieImageFileName);

            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/ekyc/verify-full")
            {
                Content = content
            };
            request.Headers.Add("X-Internal-Secret", _settings.InternalSecretKey);

            var response = await _httpClient.SendAsync(request, cancellationToken);
            var responseString = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("EKYC full verification failed with status {StatusCode}", response.StatusCode);
                return new EkycVerificationResult(false, $"Lỗi từ dịch vụ eKYC ({response.StatusCode})", false, null, null);
            }

            var apiResult = JsonSerializer.Deserialize<FastApiFullVerifyResponse>(responseString, _jsonOptions);
            if (apiResult?.Data == null)
            {
                return new EkycVerificationResult(false, apiResult?.Message ?? "Dữ liệu trả về trống", false, null, null);
            }

            var ocr = apiResult.Data.Ocr != null ? new CccdOcrResult(
                apiResult.Data.Ocr.IdNumber,
                apiResult.Data.Ocr.IdNumberMasked,
                apiResult.Data.Ocr.FullName,
                apiResult.Data.Ocr.DateOfBirth,
                apiResult.Data.Ocr.Gender,
                apiResult.Data.Ocr.Nationality,
                apiResult.Data.Ocr.ProvinceName,
                apiResult.Data.Ocr.ExpiryDate,
                apiResult.Data.Ocr.IsExpired,
                apiResult.Data.Ocr.IsValidId
            ) : null;

            var faceMatch = apiResult.Data.FaceMatch != null ? new FaceMatchResult(
                apiResult.Data.FaceMatch.IsMatched,
                apiResult.Data.FaceMatch.SimilarityScore,
                apiResult.Data.FaceMatch.Distance,
                apiResult.Data.FaceMatch.Threshold,
                apiResult.Data.FaceMatch.ModelUsed
            ) : null;

            return new EkycVerificationResult(
                apiResult.Success,
                apiResult.Message,
                apiResult.Data.IsVerified,
                ocr,
                faceMatch
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception calling eKYC service.");
            return new EkycVerificationResult(false, $"Lỗi kết nối tới AI eKYC: {ex.Message}", false, null, null);
        }
    }

    public async Task<CccdOcrResult?> ExtractCccdInfoAsync(
        Stream cardImageStream,
        string cardImageFileName,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var content = new MultipartFormDataContent();
            var cardStreamContent = new StreamContent(cardImageStream);
            cardStreamContent.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            content.Add(cardStreamContent, "card_image", cardImageFileName);

            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/ekyc/ocr")
            {
                Content = content
            };
            request.Headers.Add("X-Internal-Secret", _settings.InternalSecretKey);

            var response = await _httpClient.SendAsync(request, cancellationToken);
            var responseString = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("EKYC OCR failed with status {StatusCode}", response.StatusCode);
                return null;
            }

            var apiResult = JsonSerializer.Deserialize<FastApiOcrResponse>(responseString, _jsonOptions);
            if (apiResult?.Data == null) return null;

            return new CccdOcrResult(
                apiResult.Data.IdNumber,
                apiResult.Data.IdNumberMasked,
                apiResult.Data.FullName,
                apiResult.Data.DateOfBirth,
                apiResult.Data.Gender,
                apiResult.Data.Nationality,
                apiResult.Data.ProvinceName,
                apiResult.Data.ExpiryDate,
                apiResult.Data.IsExpired,
                apiResult.Data.IsValidId
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception calling eKYC OCR.");
            return null;
        }
    }

    private class FastApiOcrResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public FastApiCccdData? Data { get; set; }
    }

    private class FastApiFullVerifyResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public FastApiFullVerifyData? Data { get; set; }
    }

    private class FastApiFullVerifyData
    {
        [JsonPropertyName("ocr")]
        public FastApiCccdData? Ocr { get; set; }
        [JsonPropertyName("face_match")]
        public FastApiFaceData? FaceMatch { get; set; }
        [JsonPropertyName("is_verified")]
        public bool IsVerified { get; set; }
    }

    private class FastApiCccdData
    {
        [JsonPropertyName("id_number")]
        public string? IdNumber { get; set; }
        [JsonPropertyName("id_number_masked")]
        public string? IdNumberMasked { get; set; }
        [JsonPropertyName("full_name")]
        public string? FullName { get; set; }
        [JsonPropertyName("date_of_birth")]
        public string? DateOfBirth { get; set; }
        [JsonPropertyName("gender")]
        public string? Gender { get; set; }
        [JsonPropertyName("nationality")]
        public string? Nationality { get; set; }
        [JsonPropertyName("province_name")]
        public string? ProvinceName { get; set; }
        [JsonPropertyName("expiry_date")]
        public string? ExpiryDate { get; set; }
        [JsonPropertyName("is_expired")]
        public bool IsExpired { get; set; }
        [JsonPropertyName("is_valid_id")]
        public bool IsValidId { get; set; }
    }

    private class FastApiFaceData
    {
        [JsonPropertyName("is_matched")]
        public bool IsMatched { get; set; }
        [JsonPropertyName("similarity_score")]
        public double SimilarityScore { get; set; }
        [JsonPropertyName("distance")]
        public double Distance { get; set; }
        [JsonPropertyName("threshold")]
        public double Threshold { get; set; }
        [JsonPropertyName("model_used")]
        public string ModelUsed { get; set; } = string.Empty;
    }
}
