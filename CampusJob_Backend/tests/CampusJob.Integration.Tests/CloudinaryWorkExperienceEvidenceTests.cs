using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Infrastructure.Integrations.Cloudinary;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace CampusJob.Integration.Tests;

public class CloudinaryWorkExperienceEvidenceTests
{
    [Theory]
    [InlineData("jpg")]
    [InlineData("png")]
    [InlineData("webp")]
    public async Task UploadSignAndDestroyUseOnlyAuthenticatedImageNamespace(string format)
    {
        var transport = new Transport(); var storage = Storage(transport);
        await using var content = new MemoryStream(new byte[] { 1, 2, 3 });
        var reference = await storage.UploadAsync(content, format, "owner", 7);
        Assert.StartsWith("https://res.cloudinary.com/test-cloud/image/authenticated/" + Prefix(), reference);
        Assert.Equal("authenticated", transport.UploadFields["type"]);
        Assert.Equal("false", transport.UploadFields["overwrite"]);
        Assert.EndsWith("/image/upload", transport.UploadUrl);
        var access = await storage.CreateReadAccessAsync(reference, "owner", 7);
        var uri = new Uri(access.Url); var query = QueryHelpers.ParseQuery(uri.Query);
        Assert.Equal("/v1_1/test-cloud/image/download", uri.AbsolutePath);
        Assert.Equal("authenticated", query["type"]); Assert.Equal(format, query["format"]);
        Assert.False(string.IsNullOrWhiteSpace(query["signature"])); Assert.Equal("false", query["attachment"]);
        Assert.Equal(new Clock().UtcNow.AddMinutes(5), access.ExpiresAtUtc);
        Assert.DoesNotContain("dummy-secret", access.Url);
        await storage.DeleteAsync(reference, "owner", 7);
        Assert.EndsWith("/image/destroy", transport.DeleteUrl);
        Assert.Equal("authenticated", transport.Fields["type"]);
        Assert.Equal(transport.UploadFields["public_id"], transport.Fields["public_id"]);
    }
    [Theory]
    [InlineData("owner")]
    [InlineData("experience")]
    [InlineData("public")]
    [InlineData("cv")]
    [InlineData("query")]
    [InlineData("host")]
    public async Task SigningAndDeletionRejectOtherOwnersNamespacesAndInjectedReferences(string kind)
    {
        var reference = "https://res.cloudinary.com/test-cloud/image/authenticated/" + Prefix() + new string('a', 32) + ".png";
        reference = kind switch
        {
            "owner" => reference.Replace(Prefix(), "campusjob/work-experience-evidence/other/7/"),
            "experience" => reference.Replace("/7/", "/8/"),
            "public" => reference.Replace("/authenticated/", "/upload/"),
            "cv" => reference.Replace("/image/authenticated/", "/raw/authenticated/").Replace("work-experience-evidence", "cvs"),
            "query" => reference + "?signature=injected",
            _ => reference.Replace("res.cloudinary.com/", "res.cloudinary.com.evil.test/")
        };
        var storage = Storage(new Transport());
        Assert.Same(ErrorCode.WorkExperienceEvidenceReferenceInvalid, (await Assert.ThrowsAsync<AppException>(() => storage.CreateReadAccessAsync(reference, "owner", 7))).ErrorCode);
        Assert.Same(ErrorCode.WorkExperienceEvidenceReferenceInvalid, (await Assert.ThrowsAsync<AppException>(() => storage.DeleteAsync(reference, "owner", 7))).ErrorCode);
    }
    [Theory]
    [InlineData("error")]
    [InlineData("public")]
    [InlineData("raw")]
    public async Task UploadRejectsBadProviderResponseAndCompensatesWithoutLeakingProviderErrors(string failure)
    {
        var transport = new Transport { Failure = failure }; var storage = Storage(transport);
        var error = await Assert.ThrowsAsync<AppException>(() => storage.UploadAsync(new MemoryStream(new byte[] { 1 }), "png", "owner", 7));
        Assert.Same(ErrorCode.MediaUploadFailed, error.ErrorCode); Assert.DoesNotContain("dummy-secret", error.ToString());
        Assert.NotNull(transport.DeleteUrl);
    }
    [Fact]
    public async Task FailedDestroyIsReportedAndMissingConfigurationNeverProducesFakeUpload()
    {
        var transport = new Transport { DeleteResult = "error" }; var storage = Storage(transport);
        var reference = "https://res.cloudinary.com/test-cloud/image/authenticated/" + Prefix() + new string('a', 32) + ".png";
        Assert.Same(ErrorCode.MediaCleanupFailed, (await Assert.ThrowsAsync<AppException>(() => storage.DeleteAsync(reference, "owner", 7))).ErrorCode);
        var missing = new CloudinaryWorkExperienceEvidenceStorage(Options.Create(new CloudinaryCvStorageOptions()), new Clock(), new HttpClient(transport), NullLogger<CloudinaryWorkExperienceEvidenceStorage>.Instance);
        Assert.Same(ErrorCode.MediaStorageNotConfigured, (await Assert.ThrowsAsync<AppException>(() => missing.UploadAsync(new MemoryStream(new byte[] { 1 }), "png", "owner", 7))).ErrorCode);
    }
    private static string Prefix() => "campusjob/work-experience-evidence/" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("owner"))).ToLowerInvariant() + "/7/";
    private static CloudinaryWorkExperienceEvidenceStorage Storage(Transport transport) => new(Options.Create(new CloudinaryCvStorageOptions
        { CloudName = "test-cloud", ApiKey = "test-key", ApiSecret = "dummy-secret" }), new Clock(), new HttpClient(transport), NullLogger<CloudinaryWorkExperienceEvidenceStorage>.Instance);
    private sealed class Clock : IClock { public DateTime UtcNow => new(2026, 11, 10, 10, 0, 0, DateTimeKind.Utc); }
    private sealed class Transport : HttpMessageHandler
    {
        public string? Failure, UploadUrl, DeleteUrl; public string DeleteResult = "ok";
        public Dictionary<string, string> Fields = [], UploadFields = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Fields = [];
            var boundary = HeaderUtilities.RemoveQuotes(MediaTypeHeaderValue.Parse(request.Content!.Headers.ContentType!.ToString()).Boundary).Value!;
            var reader = new MultipartReader(boundary, await request.Content.ReadAsStreamAsync(token)); MultipartSection? section;
            while ((section = await reader.ReadNextSectionAsync(token)) is not null)
            {
                var name = HeaderUtilities.RemoveQuotes(ContentDispositionHeaderValue.Parse(section.ContentDisposition).Name).Value!;
                using var body = new MemoryStream(); await section.Body.CopyToAsync(body, token);
                if (name != "file") Fields[name] = Encoding.UTF8.GetString(body.ToArray());
            }
            object result;
            if (request.RequestUri!.AbsolutePath.EndsWith("/destroy")) { DeleteUrl = request.RequestUri.ToString(); result = new { result = DeleteResult }; }
            else
            {
                UploadUrl = request.RequestUri.ToString(); UploadFields = new(Fields);
                result = Failure == "error" ? (object)new { error = new { message = "dummy-secret" } } : new
                { public_id = Fields["public_id"], type = Failure == "public" ? "upload" : "authenticated", resource_type = Failure == "raw" ? "raw" : "image", format = Fields["format"], bytes = 3 };
            }
            return new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(result), Encoding.UTF8, "application/json") };
        }
    }
}
