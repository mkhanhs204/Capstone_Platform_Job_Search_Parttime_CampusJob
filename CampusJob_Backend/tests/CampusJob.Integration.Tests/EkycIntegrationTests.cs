using System.Net;
using System.Text;
using CampusJob.API.Extensions;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Infrastructure.Integrations.Ekyc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CampusJob.Integration.Tests;

public class EkycIntegrationTests
{
    [Fact]
    public async Task VerifyIdentityAsync_ShouldSendMultipartFormWithInternalSecret_AndParseOcrAndFaceMatch()
    {
        HttpRequestMessage? capturedRequest = null;
        string? capturedSecretHeader = null;
        string? capturedContentType = null;

        var handler = new StubHttpMessageHandler(req =>
        {
            capturedRequest = req;
            capturedSecretHeader = req.Headers.TryGetValues("X-Internal-Secret", out var vals)
                ? vals.FirstOrDefault()
                : null;
            capturedContentType = req.Content?.Headers.ContentType?.MediaType;

            const string json = """
            {
              "success": true,
              "message": "Xác thực eKYC thành công",
              "data": {
                "is_verified": true,
                "ocr": {
                  "id_number": "079203001234",
                  "id_number_masked": "0792****1234",
                  "full_name": "NGUYỄN VĂN A",
                  "date_of_birth": "01/01/2003",
                  "gender": "Nam",
                  "nationality": "Việt Nam",
                  "province_name": "TP. Hồ Chí Minh",
                  "expiry_date": "01/01/2028",
                  "is_expired": false,
                  "is_valid_id": true
                },
                "face_match": {
                  "is_matched": true,
                  "similarity_score": 92.5,
                  "distance": 0.18,
                  "threshold": 0.40,
                  "model_used": "ArcFace"
                }
              }
            }
            """;

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });

        var settings = Options.Create(new EkycSettings
        {
            BaseUrl = "http://localhost:8000",
            InternalSecretKey = "campusjob-ekyc-secret-2026",
            TimeoutSeconds = 30
        });

        var service = new EkycService(new HttpClient(handler), settings, NullLogger<EkycService>.Instance);

        using var cardStream = new MemoryStream(Encoding.UTF8.GetBytes("fake-cccd-bytes"));
        using var selfieStream = new MemoryStream(Encoding.UTF8.GetBytes("fake-selfie-bytes"));

        var result = await service.VerifyIdentityAsync(cardStream, "cccd.jpg", selfieStream, "selfie.jpg");

        Assert.NotNull(capturedRequest);
        Assert.Equal(HttpMethod.Post, capturedRequest!.Method);
        Assert.Equal("/api/v1/ekyc/verify-full", capturedRequest.RequestUri!.AbsolutePath);
        Assert.Equal("campusjob-ekyc-secret-2026", capturedSecretHeader);
        Assert.Equal("multipart/form-data", capturedContentType);

        Assert.True(result.Success);
        Assert.True(result.IsVerified);
        Assert.NotNull(result.Ocr);
        Assert.Equal("079203001234", result.Ocr!.IdNumber);
        Assert.Equal("0792****1234", result.Ocr.IdNumberMasked);
        Assert.Equal("NGUYỄN VĂN A", result.Ocr.FullName);
        Assert.True(result.Ocr.IsValidId);
        Assert.False(result.Ocr.IsExpired);

        Assert.NotNull(result.FaceMatch);
        Assert.True(result.FaceMatch!.IsMatched);
        Assert.Equal(92.5, result.FaceMatch.SimilarityScore);
        Assert.Equal("ArcFace", result.FaceMatch.ModelUsed);
    }

    [Fact]
    public async Task ExtractCccdInfoAsync_ShouldPostToOcrEndpoint_AndParseCccdOcrResult()
    {
        Uri? capturedUri = null;
        var handler = new StubHttpMessageHandler(req =>
        {
            capturedUri = req.RequestUri;
            const string json = """
            {
              "success": true,
              "message": "OCR thành công",
              "data": {
                "id_number": "001202009999",
                "id_number_masked": "0012****9999",
                "full_name": "TRẦN THỊ B",
                "date_of_birth": "15/05/2002",
                "gender": "Nữ",
                "nationality": "Việt Nam",
                "province_name": "Hà Nội",
                "expiry_date": "15/05/2027",
                "is_expired": false,
                "is_valid_id": true
              }
            }
            """;

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });

        var settings = Options.Create(new EkycSettings
        {
            BaseUrl = "http://localhost:8000",
            InternalSecretKey = "secret-key"
        });

        var service = new EkycService(new HttpClient(handler), settings, NullLogger<EkycService>.Instance);
        using var cardStream = new MemoryStream(Encoding.UTF8.GetBytes("fake-cccd-bytes"));

        var ocr = await service.ExtractCccdInfoAsync(cardStream, "cccd.jpg");

        Assert.NotNull(capturedUri);
        Assert.Equal("/api/v1/ekyc/ocr", capturedUri!.AbsolutePath);
        Assert.NotNull(ocr);
        Assert.Equal("001202009999", ocr!.IdNumber);
        Assert.Equal("TRẦN THỊ B", ocr.FullName);
        Assert.Equal("Hà Nội", ocr.ProvinceName);
    }

    [Fact]
    public async Task VerifyIdentityAsync_ShouldReturnGracefulFailure_WhenExternalServiceReturnsServerError()
    {
        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.InternalServerError)
            {
                Content = new StringContent("Internal AI Worker Error")
            });

        var settings = Options.Create(new EkycSettings
        {
            BaseUrl = "http://localhost:8000",
            InternalSecretKey = "secret-key"
        });

        var service = new EkycService(new HttpClient(handler), settings, NullLogger<EkycService>.Instance);
        using var cardStream = new MemoryStream(Encoding.UTF8.GetBytes("card"));
        using var selfieStream = new MemoryStream(Encoding.UTF8.GetBytes("selfie"));

        var result = await service.VerifyIdentityAsync(cardStream, "card.jpg", selfieStream, "selfie.jpg");

        Assert.False(result.Success);
        Assert.False(result.IsVerified);
        Assert.Null(result.Ocr);
        Assert.Null(result.FaceMatch);
        Assert.Contains("InternalServerError", result.Message);
    }

    [Fact]
    public void DependencyInjection_ShouldResolveEkycService()
    {
        var services = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:MyCnn"] = "Server=localhost;Port=3306;Database=campusjob;Uid=root;Pwd=test;",
                ["EkycSettings:BaseUrl"] = "http://localhost:8000",
                ["EkycSettings:InternalSecretKey"] = "test-secret"
            })
            .Build();

        services.AddLogging();
        services.AddCampusJobServices(config);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var ekycService = scope.ServiceProvider.GetService<IEkycService>();
        Assert.IsType<EkycService>(ekycService);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
