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
    [Theory]
    [InlineData("")]
    [InlineData("key\r\ninvalid")]
    [InlineData("key invalid")]
    public async Task InvalidApiKey_ReturnsModerationUnavailableWithoutSendingRequest(string key)
    {
        using var http = new HttpClient(new StubHttpMessageHandler(_ => throw new Xunit.Sdk.XunitException("Invalid credentials must not be sent.")));
        var client = new GeminiAIClient(http, Options.Create(new GeminiOptions { ApiKey = key, Model = "test" }));
        var error = await Assert.ThrowsAsync<CampusJob.Application.Common.Exceptions.AppException>(() => client.ModerateContentAsync("POST", "Nội dung kiểm thử."));
        Assert.Same(CampusJob.Application.Common.Exceptions.ErrorCode.AiModerationUnavailable, error.ErrorCode);
    }

    [Fact]
    public async Task HttpErrorResponse_CapturesGeminiErrorBodyAndLogsSystemAudit()
    {
        const string errorJson = """
        {
          "error": {
            "code": 429,
            "message": "Resource has been exhausted (e.g. check quota).",
            "status": "RESOURCE_EXHAUSTED"
          }
        }
        """;

        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent(errorJson, Encoding.UTF8, "application/json")
        });
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/")
        };
        var audit = new RecordingAudit();
        var client = new GeminiAIClient(httpClient, Options.Create(new GeminiOptions { ApiKey = "test-key", Model = "gemini-2.5-flash" }), audit);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => client.ModerateContentAsync("JOB", "Tuyển nhân viên"));

        Assert.Equal(HttpStatusCode.TooManyRequests, ex.StatusCode);
        Assert.Contains("RESOURCE_EXHAUSTED", ex.Message);
        Assert.Contains("Resource has been exhausted", ex.Message);
        var log = Assert.Single(audit.Logs);
        Assert.Equal("EXTERNAL_SERVICE_FAILED", log.EventType);
        Assert.Equal(429, log.StatusCode);
        Assert.Contains("RESOURCE_EXHAUSTED", log.Message);
    }

    private sealed class RecordingAudit : CampusJob.Application.Abstractions.Common.ISystemAudit
    {
        public List<CampusJob.Domain.Entities.SystemLog> Logs { get; } = [];
        public Task WriteAsync(CampusJob.Domain.Entities.SystemLog log, CancellationToken cancellationToken = default)
        {
            Logs.Add(log);
            return Task.CompletedTask;
        }
    }

    [Theory]
    [InlineData("gemini-test-key-2026")]
    [InlineData("  gemini-test-key-2026\r\n")]
    public async Task ModerateContentAsync_ShouldPostGenerateContentRequestWithApiKey_AndParseFindings(string configuredKey)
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
            ApiKey = configuredKey,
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
        Assert.Contains("MISLEADING_RECRUITMENT", output.GetProperty("schema").GetProperty("properties")
            .GetProperty("findings").GetProperty("items").GetProperty("properties").GetProperty("category").GetProperty("enum")
            .EnumerateArray().Select(item => item.GetString()));

        Assert.Equal(AiAnalysisStatus.Success, result.Status);
        Assert.Equal("Phát hiện dấu hiệu thu phí đặt cọc trái phép.", result.Summary);
        var finding = Assert.Single(result.Findings);
        Assert.Equal("SCAM_DEPOSIT", finding.Category);
        Assert.Equal(96.5m, finding.Confidence);
        Assert.Contains("500k", finding.Evidence);
    }

    [Fact]
    public async Task ModerateContentAsyncAcceptsMisleadingRecruitmentFinding()
    {
        var analysis = JsonSerializer.Serialize(new { findings = new[] { new { category = "MISLEADING_RECRUITMENT", confidence = 90, evidence = "20 triệu mỗi ngày" } }, summary = "Thu nhập bất thường cần kiểm tra." });
        var envelope = JsonSerializer.Serialize(new { candidates = new[] { new { finishReason = "STOP", content = new { parts = new[] { new { text = analysis } } } } } });
        using var http = new HttpClient(new StubHttpMessageHandler(_ => new(HttpStatusCode.OK)
        {
            Content = new StringContent(envelope, Encoding.UTF8, "application/json")
        })) { BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/") };
        var result = await new GeminiAIClient(http, Options.Create(new GeminiOptions { ApiKey = "test-key", Model = "test" }))
            .ModerateContentAsync("POST", "20 triệu mỗi ngày");
        Assert.Equal("MISLEADING_RECRUITMENT", Assert.Single(result.Findings).Category);
        Assert.Equal(90m, result.Findings[0].Confidence);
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
    public async Task ModerateContentAsync_ShouldSendInlineImageParts_ForCommunityPosts()
    {
        string? capturedBody = null;
        var handler = new StubHttpMessageHandler(req =>
        {
            capturedBody = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            const string geminiJson = """
            {
              "candidates": [
                {
                  "finishReason": "STOP",
                  "content": {
                    "parts": [
                      {
                        "text": "{\"findings\":[{\"category\":\"SCAM_DEPOSIT\",\"confidence\":94,\"evidence\":\"Hình ảnh đính kèm chứa mã QR yêu cầu chuyển khoản đặt cọc\"}],\"summary\":\"Hình ảnh đính kèm có dấu hiệu yêu cầu đặt cọc trái phép.\"}"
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

        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/")
        };
        var client = new GeminiAIClient(httpClient, Options.Create(new GeminiOptions
        {
            ApiKey = "gemini-test-key",
            Model = "gemini-2.5-flash"
        }));

        var sampleBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        var result = await client.ModerateContentAsync(
            "POST",
            "{\"postType\":\"Tip\",\"content\":\"Mẹo tìm việc\"}",
            [new CampusJob.Application.Abstractions.ExternalServices.AiModerationImage(sampleBytes, "image/png")]);

        Assert.Equal(AiAnalysisStatus.Success, result.Status);
        Assert.Equal("SCAM_DEPOSIT", Assert.Single(result.Findings).Category);
        Assert.NotNull(capturedBody);
        using var payload = JsonDocument.Parse(capturedBody!);
        var parts = payload.RootElement.GetProperty("contents")[0].GetProperty("parts");
        Assert.Equal(3, parts.GetArrayLength());
        Assert.Equal("image/png", parts[0].GetProperty("inlineData").GetProperty("mimeType").GetString());
        Assert.Equal(Convert.ToBase64String(sampleBytes), parts[0].GetProperty("inlineData").GetProperty("data").GetString());
        Assert.Contains("bài viết cộng đồng", parts[2].GetProperty("text").GetString());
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

    [Fact]
    public async Task ModerateContentAsync_WithImages_SendsInlineDataPartsToGemini()
    {
        string? capturedBody = null;
        var pngBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        var handler = new StubHttpMessageHandler(req =>
        {
            capturedBody = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            const string geminiJson = """
            {
              "candidates": [
                {
                  "finishReason": "STOP",
                  "content": {
                    "parts": [
                      {
                        "text": "{\"findings\":[{\"category\":\"DANGEROUS\",\"confidence\":93,\"evidence\":\"Ảnh bìa quảng cáo cờ bạc tài xỉu\"}],\"summary\":\"Ảnh bìa chứa nội dung cờ bạc vi phạm.\"}"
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

        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/")
        };
        var client = new GeminiAIClient(httpClient, Options.Create(new GeminiOptions
        {
            ApiKey = "gemini-test-key",
            Model = "gemini-2.5-flash"
        }));

        var result = await client.ModerateContentAsync(
            "JOB",
            "{\"title\":\"Tuyển cộng tác viên\"}",
            [new CampusJob.Application.Abstractions.ExternalServices.AiModerationImage(pngBytes, "image/png")]);

        Assert.NotNull(capturedBody);
        using var payload = JsonDocument.Parse(capturedBody!);
        var parts = payload.RootElement.GetProperty("contents")[0].GetProperty("parts");
        Assert.True(parts.GetArrayLength() >= 2);
        var inlineData = parts[0].GetProperty("inlineData");
        Assert.Equal("image/png", inlineData.GetProperty("mimeType").GetString());
        Assert.Equal(Convert.ToBase64String(pngBytes), inlineData.GetProperty("data").GetString());
        Assert.Equal(AiAnalysisStatus.Success, result.Status);
        Assert.Equal("DANGEROUS", Assert.Single(result.Findings).Category);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
