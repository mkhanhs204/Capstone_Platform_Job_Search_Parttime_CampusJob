using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Infrastructure.Integrations.Cloudinary;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace CampusJob.Integration.Tests;

// Runs the installed SDK against an isolated HTTP transport, not a real cloud account.
public class CloudinaryCvUploadTests
{
    [Fact]
    public async Task Upload_ShouldSendSignedRawAuthenticatedImmutableResourcesCompatibleWithReadAccess()
    {
        var transport = new ProviderTransport();
        using var http = new HttpClient(transport);
        var storage = Storage(http);
        using var first = new MemoryStream("%PDF-1.7\n%%EOF\n"u8.ToArray());
        using var second = new MemoryStream(first.ToArray());
        var reference = await storage.UploadPdfAsync(first, "owner");
        var next = await storage.UploadPdfAsync(second, "owner");
        Assert.NotEqual(reference, next);
        Assert.Equal(2, transport.UploadCalls);
        var folder = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("owner"))).ToLowerInvariant();
        Assert.Matches($"^https://res\\.cloudinary\\.com/test-cloud/raw/authenticated/campusjob/cvs/{folder}/[a-f0-9]{{32}}\\.pdf$", reference);
        Assert.Equal("https://api.cloudinary.com/v1_1/test-cloud/raw/upload", transport.UploadUrl);
        Assert.Equal("authenticated", transport.Fields["type"]);
        Assert.Equal("false", transport.Fields["overwrite"]);
        Assert.Equal("false", transport.Fields["use_filename"]);
        Assert.Equal("test-key", transport.Fields["api_key"]);
        Assert.False(string.IsNullOrEmpty(transport.Fields["signature"]));
        Assert.Equal(first.ToArray(), transport.File);
        Assert.DoesNotContain("dummy-secret", transport.Fields.Values);
        var access = await storage.CreateReadAccessAsync(reference, "owner", false);
        Assert.Contains("/raw/download?", access.Url);
        Assert.Equal(0, transport.DeleteCalls);
    }

    [Theory]
    [InlineData("error")]
    [InlineData("public")]
    [InlineData("image")]
    [InlineData("id")]
    [InlineData("bytes")]
    [InlineData("network")]
    public async Task UploadFailure_ShouldReturnSafeErrorAndCompensateOnlyGeneratedId(string failure)
    {
        var transport = new ProviderTransport { UploadFailure = failure };
        using var http = new HttpClient(transport);
        using var file = new MemoryStream("test"u8.ToArray());
        var error = await Assert.ThrowsAsync<AppException>(() => Storage(http).UploadPdfAsync(file, "owner"));
        Assert.Same(ErrorCode.ProtectedDocumentUploadFailed, error.ErrorCode);
        Assert.Equal(1, transport.DeleteCalls);
        Assert.Equal(transport.UploadedId, transport.DeletedId);
        Assert.Equal("authenticated", transport.Fields["type"]);
        Assert.Equal("https://api.cloudinary.com/v1_1/test-cloud/raw/destroy", transport.DeleteUrl);
        Assert.True(transport.Fields.ContainsKey("signature"));
        Assert.True(transport.Fields.ContainsKey("timestamp"));
        Assert.Equal("test-key", transport.Fields["api_key"]);
    }

    [Theory]
    [InlineData("ok")]
    [InlineData("not found")]
    [InlineData("error")]
    public async Task Cleanup_ShouldValidateOwnerAndProviderResult(string result)
    {
        var transport = new ProviderTransport { DeleteResult = result };
        using var http = new HttpClient(transport);
        var storage = Storage(http);
        using var file = new MemoryStream("test"u8.ToArray());
        var reference = await storage.UploadPdfAsync(file, "owner");
        var invalidOwner = await Assert.ThrowsAsync<AppException>(() => storage.DeleteUncommittedAsync(reference, "other-owner"));
        Assert.Same(ErrorCode.CvStorageReferenceInvalid, invalidOwner.ErrorCode);
        Assert.Equal(0, transport.DeleteCalls);
        if (result == "error")
            Assert.Same(ErrorCode.ProtectedDocumentCleanupFailed,
                (await Assert.ThrowsAsync<AppException>(() => storage.DeleteUncommittedAsync(reference, "owner"))).ErrorCode);
        else
            await storage.DeleteUncommittedAsync(reference, "owner");
        Assert.Equal(1, transport.DeleteCalls);
    }

    [Fact]
    public async Task MissingConfigOrPreCancelledRequest_ShouldNotContactProvider()
    {
        var transport = new ProviderTransport();
        using var http = new HttpClient(transport);
        using var file = new MemoryStream("test"u8.ToArray());
        var missing = new CloudinaryProtectedDocumentStorage(Options.Create(new CloudinaryCvStorageOptions()), new Clock(), http);
        Assert.Same(ErrorCode.ProtectedDocumentStorageNotConfigured,
            (await Assert.ThrowsAsync<AppException>(() => missing.UploadPdfAsync(file, "owner"))).ErrorCode);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Storage(http).UploadPdfAsync(file, "owner", cancellation.Token));
        Assert.Equal(0, transport.UploadCalls);
        Assert.Equal(0, transport.DeleteCalls);
    }

    [Fact]
    public async Task CancellationDuringUpload_ShouldCompensateUsingIndependentToken()
    {
        using var cancellation = new CancellationTokenSource();
        var transport = new ProviderTransport { CancelOnUpload = cancellation };
        using var http = new HttpClient(transport);
        using var file = new MemoryStream("test"u8.ToArray());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Storage(http).UploadPdfAsync(file, "owner", cancellation.Token));
        Assert.Equal(1, transport.DeleteCalls);
        Assert.Equal(transport.UploadedId, transport.DeletedId);
    }

    [Fact]
    public async Task FailedCleanup_ShouldNotHideUploadError()
    {
        var transport = new ProviderTransport { UploadFailure = "error", DeleteResult = "error" };
        using var http = new HttpClient(transport);
        using var file = new MemoryStream("test"u8.ToArray());
        var error = await Assert.ThrowsAsync<AppException>(() => Storage(http).UploadPdfAsync(file, "owner"));
        Assert.Same(ErrorCode.ProtectedDocumentUploadFailed, error.ErrorCode);
        Assert.Equal(1, transport.DeleteCalls);
    }

    private static CloudinaryProtectedDocumentStorage Storage(HttpClient client) => new(Options.Create(new CloudinaryCvStorageOptions
    { CloudName = "test-cloud", ApiKey = "test-key", ApiSecret = "dummy-secret" }), new Clock(), client);

    private sealed class Clock : IClock
    {
        public DateTime UtcNow => new(2026, 10, 24, 12, 0, 0, DateTimeKind.Utc);
    }

    private sealed class ProviderTransport : HttpMessageHandler
    {
        public string? UploadFailure { get; init; }
        public string DeleteResult { get; init; } = "ok";
        public CancellationTokenSource? CancelOnUpload { get; init; }
        public int UploadCalls { get; private set; }
        public int DeleteCalls { get; private set; }
        public string? UploadUrl { get; private set; }
        public string? DeleteUrl { get; private set; }
        public string? UploadedId { get; private set; }
        public string? DeletedId { get; private set; }
        public byte[] File { get; private set; } = [];
        public Dictionary<string, string> Fields { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Fields.Clear();
            var contentType = MediaTypeHeaderValue.Parse(request.Content!.Headers.ContentType!.ToString());
            var boundary = HeaderUtilities.RemoveQuotes(contentType.Boundary).Value!;
            var reader = new MultipartReader(boundary, await request.Content.ReadAsStreamAsync(cancellationToken));
            MultipartSection? section;
            while ((section = await reader.ReadNextSectionAsync(cancellationToken)) is not null)
            {
                var disposition = ContentDispositionHeaderValue.Parse(section.ContentDisposition);
                var name = HeaderUtilities.RemoveQuotes(disposition.Name).Value!;
                using var body = new MemoryStream();
                await section.Body.CopyToAsync(body, cancellationToken);
                if (name == "file") File = body.ToArray();
                else Fields[name] = Encoding.UTF8.GetString(body.ToArray());
            }
            object result;
            if (request.RequestUri!.AbsolutePath.EndsWith("/destroy"))
            {
                DeleteCalls++;
                DeletedId = Fields["public_id"];
                DeleteUrl = request.RequestUri.ToString();
                result = new { result = DeleteResult };
            }
            else
            {
                UploadCalls++;
                UploadUrl = request.RequestUri.ToString();
                UploadedId = Fields["public_id"];
                CancelOnUpload?.Cancel();
                cancellationToken.ThrowIfCancellationRequested();
                if (UploadFailure == "network") throw new HttpRequestException("dummy-secret must not escape");
                result = UploadFailure == "error" ? (object)new { error = new { message = "dummy-secret must not escape" } } : new
                {
                    public_id = UploadFailure == "id" ? "unexpected-id" : UploadedId,
                    type = UploadFailure == "public" ? "upload" : "authenticated",
                    resource_type = UploadFailure == "image" ? "image" : "raw",
                    bytes = UploadFailure == "bytes" ? -1 : File.Length
                };
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(result), Encoding.UTF8, "application/json") };
        }
    }
}
