using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure;
using CampusJob.Infrastructure.Integrations.Cloudinary;
using CampusJob.Infrastructure.Integrations.Gemini;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Integration.Tests;

// All HTTP requests use in-memory handlers.
public class CandidateEvaluationPreparationTests
{
    private const string SignedCvUrl =
        "https://api.cloudinary.com/v1_1/test-cloud/raw/download?public_id=private-cv&signature=test-sensitive-signature";

    [Fact]
    public async Task RegisteredReader_ShouldReadPrivateCvWithoutLoggingItsSignedUrl()
    {
        var logs = new CapturingLoggerProvider();
        var handler = new StubHttpHandler(() => new ByteArrayContent(Encoding.ASCII.GetBytes("%PDF-1.7\n")));
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Cloudinary:CloudName"] = "test-cloud"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging(builder => builder
            .ClearProviders()
            .SetMinimumLevel(LogLevel.Information)
            .AddProvider(logs));
        services.AddInfrastructure(configuration);
        services.AddSingleton<IProtectedDocumentStorage>(new StubProtectedStorage());
        // Override only the transport, retaining the production client's logging configuration.
        services.AddHttpClient<ICandidateDocumentReader, CloudinaryCandidateDocumentReader>()
            .ConfigurePrimaryHttpMessageHandler(() => handler);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var reader = scope.ServiceProvider.GetRequiredService<ICandidateDocumentReader>();

        var result = await reader.ReadCvAsync("snapshot-reference", "owner");

        Assert.Equal("cv", result.SourceId);
        Assert.Equal("application/pdf", result.MimeType);
        Assert.Equal(Encoding.ASCII.GetBytes("%PDF-1.7\n"), result.Content);
        Assert.Equal(1, handler.RequestCount);
        Assert.DoesNotContain(logs.Messages, message =>
            message.Contains("test-sensitive-signature", StringComparison.Ordinal) ||
            message.Contains("private-cv", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("http://res.cloudinary.com/test-cloud/image/upload/file.png")]
    [InlineData("https://res.cloudinary.com.evil.example/test-cloud/image/upload/file.png")]
    [InlineData("https://res.cloudinary.com/other-cloud/image/upload/file.png")]
    [InlineData("https://res.cloudinary.com/test-cloud/video/upload/file.png")]
    [InlineData("https://localhost/test-cloud/image/upload/file.png")]
    [InlineData("https://user@res.cloudinary.com/test-cloud/image/upload/file.png")]
    [InlineData("https://res.cloudinary.com:8443/test-cloud/image/upload/file.png")]
    public async Task Reader_ShouldRejectUntrustedImageUrlsBeforeSendingRequests(string url)
    {
        var handler = new StubHttpHandler(() => new ByteArrayContent(Array.Empty<byte>()));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        await Assert.ThrowsAsync<InvalidDataException>(() => reader.ReadPortfolioImageAsync(12, url));

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task Reader_ShouldRejectAnImageThatExceedsTheDownloadLimit()
    {
        var handler = new StubHttpHandler(() => new ByteArrayContent(new byte[3 * 1024 * 1024 + 1]));
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        await Assert.ThrowsAsync<InvalidDataException>(() => reader.ReadPortfolioImageAsync(
            12, "https://res.cloudinary.com/test-cloud/image/upload/file.png"));
    }

    [Fact]
    public async Task Reader_ShouldRejectHtmlEvenWhenTheServerClaimsItIsAnImage()
    {
        var handler = new StubHttpHandler(() =>
        {
            var content = new ByteArrayContent(Encoding.UTF8.GetBytes("<html>Not an image</html>"));
            content.Headers.ContentType = new("image/png");
            return content;
        });
        using var client = new HttpClient(handler);
        var reader = CreateReader(client);

        await Assert.ThrowsAsync<InvalidDataException>(() => reader.ReadPortfolioImageAsync(
            12, "https://res.cloudinary.com/test-cloud/image/upload/file.png"));
    }

    [Fact]
    public async Task GeminiClient_SendsScoringRulesAndReadsTypedEvidence()
    {
        const string providerOutput = """
            { "evaluations": [
              {
                "criterionId": 101, "matchStatus": "MATCH", "aiReason": "CV ghi Toán THPT 8,8.",
                "matchPercentage": 100, "candidateMathExamScore": 8.8
              },
              {
                "criterionId": 102, "matchStatus": "MATCH", "aiReason": "Có lịch rảnh.",
                "matchPercentage": 100, "tutoringEvidence": { "availableTeachingIsoDays": [2, 4, 6] }
              }
            ] }
            """;
        var providerResponse = JsonSerializer.Serialize(new
        {
            candidates = new[] { new { content = new { parts = new[] { new { text = providerOutput } } } } }
        });
        var handler = new StubHttpHandler(() => new StringContent(providerResponse, Encoding.UTF8, "application/json"));
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://gemini.example/") };
        var client = new GeminiCandidateEvaluationClient(httpClient,
            Options.Create(new GeminiOptions { Model = "test-model", ApiKey = "test-key" }));
        var input = new CandidateEvaluationInput("Gia sư Toán THCS", "Dạy kèm",
            [
                new(101, "Nền tảng Toán", "Toán THPT từ 8,0", true, CandidateCriterionScoringRule.RequiredTutorMath),
                new(102, "Lịch dạy", "19h–21h", false, CandidateCriterionScoringRule.TeachingSchedule)
            ],
            [new("cover-letter", "Toán 8,8. Rảnh thứ 3, 5, 7.")],
            [],
            new CandidateTeachingSchedule([2, 4, 6], TimeSpan.FromHours(19), TimeSpan.FromHours(21)));

        var results = await client.EvaluateAsync(input);

        using var request = JsonDocument.Parse(handler.RequestBody!);
        using var payload = JsonDocument.Parse(request.RootElement.GetProperty("contents")[0]
            .GetProperty("parts")[0].GetProperty("text").GetString()!);
        var systemPrompt = request.RootElement.GetProperty("systemInstruction").GetProperty("parts")[0]
            .GetProperty("text").GetString()!;
        Assert.Contains("- RequiredTutorMath:", systemPrompt);
        Assert.Contains("- TeachingSchedule:", systemPrompt);
        Assert.DoesNotContain("MathExamScore:", systemPrompt);
        Assert.DoesNotContain("FixedTeachingSchedule", systemPrompt);
        Assert.DoesNotContain("minimumCommitmentMonths", systemPrompt);
        Assert.Equal("RequiredTutorMath", payload.RootElement.GetProperty("criteria")[0].GetProperty("scoringRule").GetString());
        Assert.Equal(2, payload.RootElement.GetProperty("requiredTeachingSchedule").GetProperty("isoDays")[0].GetInt32());
        Assert.Equal(8.8m, results[0].CandidateMathExamScore);
        Assert.Equal(new[] { 2, 4, 6 }, results[1].TutoringEvidence!.AvailableTeachingIsoDays);
    }

    [Fact]
    public async Task GeminiClient_PreservesGeneralScoreAndOmitsSpecializedFields()
    {
        const string providerOutput = """
            { "evaluations": [
              { "criterionId": 201, "matchStatus": "NO_MATCH", "aiReason": "Ứng viên xác nhận rảnh 3 trong 4 ca.", "matchPercentage": 75 }
            ] }
            """;
        var providerResponse = JsonSerializer.Serialize(new
        {
            candidates = new[] { new { content = new { parts = new[] { new { text = providerOutput } } } } }
        });
        var handler = new StubHttpHandler(() => new StringContent(providerResponse, Encoding.UTF8, "application/json"));
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://gemini.example/") };
        var client = new GeminiCandidateEvaluationClient(httpClient,
            Options.Create(new GeminiOptions { Model = "test-model", ApiKey = "test-key" }));
        var input = new CandidateEvaluationInput("Nhân viên Pha chế", "Pha chế đồ uống",
            [new(201, "Lịch rảnh", "Đáp ứng 4 ca mỗi tuần", false, CandidateCriterionScoringRule.General)],
            [new("cover-letter", "Em có thể làm 3 ca mỗi tuần.")],
            []);

        var result = Assert.Single(await client.EvaluateAsync(input));
        Assert.Equal(CriteriaMatchStatus.NoMatch, result.MatchStatus);
        Assert.Equal(75m, result.MatchPercentage);

        using var request = JsonDocument.Parse(handler.RequestBody!);
        var systemPrompt = request.RootElement
            .GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString()!;
        Assert.Contains("prompt injection", systemPrompt);
        Assert.Contains("profile:work-experiences", systemPrompt);
        Assert.Contains("Trả về UNKNOWN", systemPrompt);
        Assert.Contains("aiReason", systemPrompt);
        Assert.Contains("scoringRule General và hồ sơ có đủ dữ kiện để chấm, dùng thang 0–100", systemPrompt);
        Assert.DoesNotContain("Dự kiến dạy", systemPrompt);
        Assert.DoesNotContain("địa điểm dạy", systemPrompt);
        Assert.DoesNotContain("ca dạy", systemPrompt);
        Assert.DoesNotContain("LowerSecondaryTutoring", systemPrompt);
        Assert.DoesNotContain("candidateIeltsBand", systemPrompt);
        Assert.DoesNotContain("candidateMathExamScore", systemPrompt);

        var itemProperties = request.RootElement
            .GetProperty("generationConfig").GetProperty("responseFormat").GetProperty("text")
            .GetProperty("schema").GetProperty("properties").GetProperty("evaluations")
            .GetProperty("items").GetProperty("properties");
        Assert.False(itemProperties.TryGetProperty("tutoringEvidence", out _));
        Assert.False(itemProperties.TryGetProperty("candidateIeltsBand", out _));
        Assert.False(itemProperties.TryGetProperty("candidateMathExamScore", out _));
    }

    [Fact]
    public void PromptBuilder_IncludesOnlyRuleAddendaAndSchemaFieldsForActiveRules()
    {
        var (prompt, schema) = GeminiCandidateEvaluationPromptBuilder.Build(
            [CandidateCriterionScoringRule.FixedTeachingSchedule]);

        Assert.Contains("- FixedTeachingSchedule: Trong tutoringEvidence, availableTeachingIsoDays", prompt);
        Assert.Contains("- FixedTeachingSchedule: Trong tutoringEvidence, minimumCommitmentMonths", prompt);
        Assert.DoesNotContain("- TeachingSchedule:", prompt);
        Assert.DoesNotContain("- TeachingCommitment:", prompt);
        Assert.DoesNotContain("LowerSecondaryTutoring", prompt);
        Assert.DoesNotContain("EnglishProficiency", prompt);
        Assert.DoesNotContain("candidateMathExamScore", prompt);

        var itemProperties = schema.GetProperty("properties").GetProperty("evaluations")
            .GetProperty("items").GetProperty("properties");
        Assert.False(itemProperties.TryGetProperty("candidateIeltsBand", out _));
        Assert.False(itemProperties.TryGetProperty("candidateMathExamScore", out _));
        var evidenceProps = itemProperties.GetProperty("tutoringEvidence").GetProperty("properties");
        Assert.True(evidenceProps.TryGetProperty("availableTeachingIsoDays", out _));
        Assert.True(evidenceProps.TryGetProperty("minimumCommitmentMonths", out _));
        Assert.True(evidenceProps.TryGetProperty("maximumCommitmentMonths", out _));
        Assert.False(evidenceProps.TryGetProperty("hasLowerSecondaryTutoring", out _));
        Assert.False(evidenceProps.TryGetProperty("hasDetailedTeachingMethod", out _));
    }

    [Fact]
    public void PromptBuilder_EmitsSharedInstructionsOnceWhenRulesOverlapOrRepeat()
    {
        var (prompt, _) = GeminiCandidateEvaluationPromptBuilder.Build(
            [
                CandidateCriterionScoringRule.TeachingSchedule,
                CandidateCriterionScoringRule.FixedTeachingSchedule,
                CandidateCriterionScoringRule.TeachingSchedule
            ]);

        Assert.Contains("- TeachingSchedule, FixedTeachingSchedule: Trong tutoringEvidence, availableTeachingIsoDays", prompt);
        Assert.Equal(2, prompt.Split("availableTeachingIsoDays", StringSplitOptions.None).Length);
        Assert.DoesNotContain("LowerSecondaryTutoring", prompt);
    }

    [Fact]
    public async Task Builder_ShouldUseTheCvSnapshotAndDownloadOnlyTheFirstThreeOrderedImages()
    {
        var reader = new RecordingDocumentReader();
        var builder = new CandidateEvaluationInputBuilder(reader);
        var criteria = new[] { new CandidateCriterionInput(101, "TOEIC", ">= 650", true) };
        var portfolio = new[]
        {
            Image(4, 4), Image(2, 2),
            new JobSeekerPortfolioMedia
            {
                Id = 5, MediaType = PortfolioMediaType.Link, DisplayOrder = 0,
                MediaUrl = "https://example.com/portfolio", Caption = "  Project description  "
            },
            Image(1, 1), Image(3, 3)
        };

        var input = await builder.BuildAsync(
            "Job", "Description", criteria, "owner", "submitted-cv-reference",
            "  Cover letter  ", portfolio);

        Assert.Equal(("submitted-cv-reference", "owner"), reader.CvRead);
        Assert.Equal(new long[] { 1, 2, 3 }, reader.ImageIds);
        Assert.Equal(4, input.Documents.Count);
        Assert.Equal(criteria, input.Criteria);
        Assert.Contains(input.TextSources, source =>
            source.SourceId == "cover-letter" && source.Text == "Cover letter");
        Assert.Contains(input.TextSources, source =>
            source.SourceId == "portfolio:5:caption" && source.Text == "Project description");
    }

    private static CloudinaryCandidateDocumentReader CreateReader(HttpClient client) =>
        new(client, new StubProtectedStorage(), Options.Create(new CloudinaryCvStorageOptions
        {
            CloudName = "test-cloud"
        }));

    private static JobSeekerPortfolioMedia Image(long id, int displayOrder) => new()
    {
        Id = id, MediaType = PortfolioMediaType.Image, DisplayOrder = displayOrder,
        MediaUrl = $"https://res.cloudinary.com/test-cloud/image/upload/{id}.png"
    };

    private sealed class StubHttpHandler(Func<HttpContent> createContent) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }
        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequestCount++;
            RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = createContent()
            };
        }
    }

    private sealed class StubProtectedStorage : IProtectedDocumentStorage
    {
        public Task<ProtectedDocumentAccess> CreateReadAccessAsync(
            string resourceReference, string ownerId, bool download,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ProtectedDocumentAccess(SignedCvUrl, DateTime.UtcNow.AddMinutes(5)));

        public Task<string> UploadPdfAsync(Stream content, string ownerId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task DeleteUncommittedAsync(string resourceReference, string ownerId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class RecordingDocumentReader : ICandidateDocumentReader
    {
        public (string Reference, string Owner)? CvRead { get; private set; }
        public List<long> ImageIds { get; } = [];

        public Task<CandidateDocument> ReadCvAsync(string resourceReference, string jobSeekerId,
            CancellationToken cancellationToken = default)
        {
            CvRead = (resourceReference, jobSeekerId);
            return Task.FromResult(new CandidateDocument("cv", "application/pdf", []));
        }

        public Task<CandidateDocument> ReadPortfolioImageAsync(long mediaId, string mediaUrl,
            CancellationToken cancellationToken = default)
        {
            ImageIds.Add(mediaId);
            return Task.FromResult(new CandidateDocument($"portfolio:{mediaId}:image", "image/png", []));
        }
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<string> Messages { get; } = new();
        public ILogger CreateLogger(string categoryName) => new CapturingLogger(Messages);
        public void Dispose() { }

        private sealed class CapturingLogger(ConcurrentQueue<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
                Exception? exception, Func<TState, Exception?, string> formatter) =>
                messages.Enqueue(formatter(state, exception));
        }
    }
}
