using System.Net;
using System.Text;
using System.Text.Json;
using CampusJob.Infrastructure.Integrations.Cloudinary;
using CampusJob.Application.Common.Exceptions;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Net.Http.Headers;

namespace CampusJob.Integration.Tests;

public class CloudinaryFileStorageTests
{
    [Fact]
    public async Task UploadImage_ShouldUseImageUploadEndpointAndPreserveFolderAndPublicId()
    {
        var transport = new MediaProviderTransport();
        using var http = new HttpClient(transport);
        var storage = ConfiguredStorage(http);
        using var stream = new MemoryStream([0xFF, 0xD8, 0xFF, 0xE0]);

        var url = await storage.UploadFileAsync(
            stream,
            "portfolio/jobseeker-1/11111111222233334444555566667777.jpg",
            "image/jpeg");

        Assert.Equal("https://api.cloudinary.com/v1_1/test-cloud/image/upload", transport.LastRequestUrl);
        Assert.Equal("portfolio/jobseeker-1", transport.Fields["folder"]);
        Assert.Equal("11111111222233334444555566667777", transport.Fields["public_id"]);
        Assert.Equal("true", transport.Fields["overwrite"]);
        Assert.Equal("https://res.cloudinary.com/test-cloud/image/upload/v1700000000/portfolio/jobseeker-1/11111111222233334444555566667777.jpg", url);
    }

    [Fact]
    public async Task UploadVideo_ShouldUseVideoUploadEndpointAndPreserveFolderAndPublicId()
    {
        var transport = new MediaProviderTransport();
        using var http = new HttpClient(transport);
        var storage = ConfiguredStorage(http);
        using var stream = new MemoryStream([0x00, 0x00, 0x00, 0x18]);

        var url = await storage.UploadFileAsync(
            stream,
            "portfolio/jobseeker-1/aaaaaaaabbbbccccddddeeeeffff0000.mp4",
            "video/mp4");

        Assert.Equal("https://api.cloudinary.com/v1_1/test-cloud/video/upload", transport.LastRequestUrl);
        Assert.Equal("portfolio/jobseeker-1", transport.Fields["folder"]);
        Assert.Equal("aaaaaaaabbbbccccddddeeeeffff0000", transport.Fields["public_id"]);
        Assert.Equal("true", transport.Fields["overwrite"]);
        Assert.Equal("https://res.cloudinary.com/test-cloud/video/upload/v1700000000/portfolio/jobseeker-1/aaaaaaaabbbbccccddddeeeeffff0000.mp4", url);
    }

    [Theory]
    [InlineData(
        "https://res.cloudinary.com/test-cloud/image/upload/v1700000000/portfolio/jobseeker-1/11111111222233334444555566667777.jpg",
        "https://api.cloudinary.com/v1_1/test-cloud/image/destroy",
        "portfolio/jobseeker-1/11111111222233334444555566667777")]
    [InlineData(
        "https://res.cloudinary.com/test-cloud/image/upload/users/user-99/avatar/99999999888877776666555544443333.png",
        "https://api.cloudinary.com/v1_1/test-cloud/image/destroy",
        "users/user-99/avatar/99999999888877776666555544443333")]
    [InlineData(
        "https://res.cloudinary.com/test-cloud/video/upload/v1700000000/portfolio/jobseeker-1/aaaaaaaabbbbccccddddeeeeffff0000.mp4",
        "https://api.cloudinary.com/v1_1/test-cloud/video/destroy",
        "portfolio/jobseeker-1/aaaaaaaabbbbccccddddeeeeffff0000")]
    public async Task DeleteFile_ShouldExtractFullFolderScopedPublicIdAndResourceType(
        string fileUrl, string expectedDestroyEndpoint, string expectedPublicId)
    {
        var transport = new MediaProviderTransport();
        using var http = new HttpClient(transport);
        var storage = ConfiguredStorage(http);

        await storage.DeleteFileAsync(fileUrl);

        Assert.Equal(expectedDestroyEndpoint, transport.LastRequestUrl);
        Assert.Equal(expectedPublicId, transport.Fields["public_id"]);
        Assert.Equal("true", transport.Fields["invalidate"]);
    }

    [Theory]
    [InlineData("portfolio/jobseeker-1/pic.jpg", "image/jpeg")]
    [InlineData("portfolio/jobseeker-1/clip.mp4", "video/mp4")]
    public async Task UnconfiguredStorage_ShouldRejectUploadAndDeletionInsteadOfInventingAUrl(
        string fileName, string contentType)
    {
        var storage = new CloudinaryFileStorage();
        using var stream = new MemoryStream([1, 2, 3]);

        Assert.Same(ErrorCode.MediaStorageNotConfigured,
            (await Assert.ThrowsAsync<AppException>(() => storage.UploadFileAsync(stream, fileName, contentType))).ErrorCode);
        Assert.Equal(0, stream.Position);
        Assert.Same(ErrorCode.MediaStorageNotConfigured,
            (await Assert.ThrowsAsync<AppException>(() => storage.DeleteFileAsync("https://res.cloudinary.com/test-cloud/image/upload/file.jpg"))).ErrorCode);
    }

    [Theory]
    [InlineData("ok", 200, false)]
    [InlineData("not found", 200, false)]
    [InlineData("error", 200, true)]
    [InlineData("error", 400, true)]
    [InlineData("unknown", 200, true)]
    public async Task DeletionChecksProviderStatusAndDoesNotExposeProviderSecrets(string result, int status, bool fails)
    {
        var transport = new MediaProviderTransport { DeleteResult = result, DeleteStatus = (HttpStatusCode)status };
        using var http = new HttpClient(transport);
        var storage = ConfiguredStorage(http);
        const string url = "https://res.cloudinary.com/test-cloud/image/upload/v1700000000/portfolio/owner/file.jpg";
        if (!fails) await storage.DeleteFileAsync(url);
        else
        {
            var error = await Assert.ThrowsAsync<AppException>(() => storage.DeleteFileAsync(url));
            Assert.Same(ErrorCode.MediaCleanupFailed, error.ErrorCode);
            Assert.DoesNotContain("provider-secret", error.Message);
        }
    }

    [Theory]
    [InlineData("https://other.test/test-cloud/image/upload/file.jpg")]
    [InlineData("https://res.cloudinary.com/another-cloud/image/upload/file.jpg")]
    public async Task DeletionNeverMapsForeignUrlsIntoTheConfiguredCloud(string url)
    {
        var transport = new MediaProviderTransport();
        using var http = new HttpClient(transport);
        await ConfiguredStorage(http).DeleteFileAsync(url);
        Assert.Null(transport.LastRequestUrl);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UploadFailureUsesAnErrorCodeInsteadOfAnEmptyOrProviderSuppliedError(bool missingUrl)
    {
        var transport = new MediaProviderTransport { UploadFailure = true, MissingUrl = missingUrl };
        using var http = new HttpClient(transport);
        using var file = new MemoryStream([1, 2, 3]);
        var error = await Assert.ThrowsAsync<AppException>(() => ConfiguredStorage(http).UploadFileAsync(file, "portfolio/owner/file.jpg", "image/jpeg"));
        Assert.Same(ErrorCode.MediaUploadFailed, error.ErrorCode);
        Assert.DoesNotContain("provider-secret", error.Message);
    }

    private static CloudinaryFileStorage ConfiguredStorage(HttpClient httpClient)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Cloudinary:CloudName"] = "test-cloud",
                ["Cloudinary:ApiKey"] = "test-key",
                ["Cloudinary:ApiSecret"] = "test-secret"
            })
            .Build();

        return new CloudinaryFileStorage(configuration, httpClient);
    }

    private sealed class MediaProviderTransport : HttpMessageHandler
    {
        public string DeleteResult { get; init; } = "ok";
        public HttpStatusCode DeleteStatus { get; init; } = HttpStatusCode.OK;
        public bool UploadFailure { get; init; }
        public bool MissingUrl { get; init; }
        public string? LastRequestUrl { get; private set; }
        public Dictionary<string, string> Fields { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Fields.Clear();
            LastRequestUrl = request.RequestUri?.ToString();

            if (request.Content is not null)
            {
                var contentType = MediaTypeHeaderValue.Parse(request.Content.Headers.ContentType!.ToString());
                if (contentType.MediaType.Equals("multipart/form-data", StringComparison.OrdinalIgnoreCase))
                {
                    var boundary = HeaderUtilities.RemoveQuotes(contentType.Boundary).Value!;
                    var reader = new MultipartReader(boundary, await request.Content.ReadAsStreamAsync(cancellationToken));
                    MultipartSection? section;
                    while ((section = await reader.ReadNextSectionAsync(cancellationToken)) is not null)
                    {
                        var disposition = ContentDispositionHeaderValue.Parse(section.ContentDisposition);
                        var name = HeaderUtilities.RemoveQuotes(disposition.Name).Value!;
                        if (name == "file")
                            continue;
                        using var body = new MemoryStream();
                        await section.Body.CopyToAsync(body, cancellationToken);
                        Fields[name] = Encoding.UTF8.GetString(body.ToArray());
                    }
                }
                else
                {
                    var formBody = await request.Content.ReadAsStringAsync(cancellationToken);
                    foreach (var pair in QueryHelpers.ParseQuery(formBody))
                    {
                        Fields[pair.Key] = pair.Value.ToString();
                    }
                }
            }

            if (request.RequestUri!.AbsolutePath.EndsWith("/destroy", StringComparison.Ordinal))
            {
                var response = JsonResponse(DeleteResult == "error" ? (object)new { error = new { message = "provider-secret" } } : new { result = DeleteResult });
                response.StatusCode = DeleteStatus;
                return response;
            }

            if (UploadFailure) return JsonResponse(MissingUrl ? (object)new { public_id = "file" } : new { error = new { message = "provider-secret" } });

            var isVideo = request.RequestUri.AbsolutePath.Contains("/video/", StringComparison.Ordinal);
            var ext = isVideo ? ".mp4" : ".jpg";
            var resourceType = isVideo ? "video" : "image";
            var folder = Fields.TryGetValue("folder", out var f) && !string.IsNullOrWhiteSpace(f) ? f + "/" : string.Empty;
            var publicId = Fields.TryGetValue("public_id", out var id) ? id : "generated";
            var secureUrl = $"https://res.cloudinary.com/test-cloud/{resourceType}/upload/v1700000000/{folder}{publicId}{ext}";

            return JsonResponse(new
            {
                public_id = folder + publicId,
                resource_type = resourceType,
                secure_url = secureUrl,
                url = secureUrl
            });
        }

        private static HttpResponseMessage JsonResponse(object payload) =>
            new(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
            };
    }
}

