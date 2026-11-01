using System.Collections.Concurrent;
using System.Net;
using System.Text;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure;
using CampusJob.Infrastructure.Integrations.Cloudinary;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Integration.Tests;

// All downloads use an in-memory handler; no Cloudinary account or network is needed.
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

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = createContent()
            });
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
