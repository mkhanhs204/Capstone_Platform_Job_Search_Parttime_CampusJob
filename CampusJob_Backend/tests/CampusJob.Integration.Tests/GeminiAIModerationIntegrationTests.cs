using System.Net;
using System.Text;
using System.Text.Json;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Infrastructure.Integrations.Gemini;
using Microsoft.Extensions.Options;
using Xunit;

namespace CampusJob.Integration.Tests;

public class GeminiAIModerationIntegrationTests
{
    [Fact]
    public async Task ModerateContentAsync_ShouldPostGenerateContentRequestWithApiKey_AndParseFindings()
    {
        HttpRequestMessage? capturedRequest = null;
        string? capturedApiKey = null;
        string? capturedBody = null;

        var handler = new StubHttpMessageHandler(req =>
        {
            capturedRequest = req;
            capturedBody = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            capturedApiKey = req.Headers.TryGetValues("x-goog-api-key", out var vals)
                ? vals.FirstOrDefault()
                : null;

            const string geminiJson = """
            {
              "candidates": [
                {
                  "finishReason": "STOP",
                  "content": {
                    "parts": [
                      {
                        "text": "{\"findings\":[{\"category\":\"SCAM_DEPOSIT\",\"confidence\":96.5,\"evidence\":\"Ứng viên nộp phí đặt cọc đồng phục 500k trước khi nhận việc\"}],\"summary\":\"Phát hiện dấu hiệu thu phí đặt cọc trái phép.\"}"
                      }
                    ]
                  }
                }
              ]
            }
            """;

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(geminiJson, Encoding.UTF8, "application/json")
            };
        });

        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/")
        };
        var options = Options.Create(new GeminiOptions
        {
            ApiKey = "gemini-test-key-2026",
            Model = "gemini-2.5-flash"
        });

        var client = new GeminiAIClient(httpClient, options);

        var result = await client.ModerateContentAsync(
            "JOB",
            "Tuyển nhân viên đóng gói tại nhà. Ứng viên nộp phí đặt cọc đồng phục 500k trước khi nhận việc.");

        Assert.NotNull(capturedRequest);
        Assert.Equal(HttpMethod.Post, capturedRequest!.Method);
        Assert.EndsWith("models/gemini-2.5-flash:generateContent", capturedRequest.RequestUri!.AbsolutePath);
        Assert.Equal("gemini-test-key-2026", capturedApiKey);

        using var payload = JsonDocument.Parse(capturedBody!);
        var output = payload.RootElement.GetProperty("generationConfig")
            .GetProperty("responseFormat").GetProperty("text");
        Assert.Equal("APPLICATION_JSON", output.GetProperty("mimeType").GetString());
        Assert.True(output.GetProperty("schema").GetProperty("properties").TryGetProperty("findings", out _));

        Assert.Equal(AiAnalysisStatus.Success, result.Status);
        Assert.Equal("Phát hiện dấu hiệu thu phí đặt cọc trái phép.", result.Summary);
        var finding = Assert.Single(result.Findings);
        Assert.Equal("SCAM_DEPOSIT", finding.Category);
        Assert.Equal(96.5m, finding.Confidence);
        Assert.Contains("500k", finding.Evidence);
    }

    [Fact]
    public async Task ModerateContentAsync_ShouldReturnBlockedStatus_WhenPromptFeedbackHasBlockReason()
    {
        var handler = new StubHttpMessageHandler(_ =>
        {
            const string blockedJson = """
            {
              "promptFeedback": {
                "blockReason": "SAFETY"
              }
            }
            """;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(blockedJson, Encoding.UTF8, "application/json")
            };
        });

        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/")
        };
        var options = Options.Create(new GeminiOptions
        {
            ApiKey = "gemini-test-key",
            Model = "gemini-2.5-flash"
        });

        var client = new GeminiAIClient(httpClient, options);

        var result = await client.ModerateContentAsync("COMMUNITY_POST", "Nội dung bị chặn bởi bộ lọc an toàn");

        Assert.Equal(AiAnalysisStatus.Blocked, result.Status);
        Assert.Empty(result.Findings);
        Assert.Contains("SAFETY", result.Summary);
    }

    [Fact]
    public async Task ModerateContentAsync_ShouldThrowInvalidDataException_WhenCategoryIsUnsupported()
    {
        var handler = new StubHttpMessageHandler(_ =>
        {
            const string invalidCategoryJson = """
            {
              "candidates": [
                {
                  "finishReason": "STOP",
                  "content": {
                    "parts": [
                      {
                        "text": "{\"findings\":[{\"category\":\"UNKNOWN_CATEGORY\",\"confidence\":80,\"evidence\":\"abc\"}],\"summary\":\"Test\"}"
                      }
                    ]
                  }
                }
              ]
            }
            """;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(invalidCategoryJson, Encoding.UTF8, "application/json")
            };
        });

        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/")
        };
        var options = Options.Create(new GeminiOptions
        {
            ApiKey = "gemini-test-key",
            Model = "gemini-2.5-flash"
        });

        var client = new GeminiAIClient(httpClient, options);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            client.ModerateContentAsync("JOB", "Nội dung kiểm tra"));
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
