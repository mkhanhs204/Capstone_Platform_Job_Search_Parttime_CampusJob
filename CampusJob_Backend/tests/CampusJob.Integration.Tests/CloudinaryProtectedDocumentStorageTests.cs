using System.Security.Cryptography;
using System.Text;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Infrastructure.Integrations.Cloudinary;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace CampusJob.Integration.Tests;

// Exercises the installed SDK's local signing only; no live Cloudinary account or network calls.
public class CloudinaryProtectedDocumentStorageTests
{
    private const string FileName = "11111111111111111111111111111111.pdf";
    private static readonly DateTime Now = new(2026, 10, 24, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Access_ShouldSignRawAuthenticatedPdfWithExplicitExpiryAndDisposition(bool download)
    {
        var options = ConfiguredOptions();
        var result = await Storage(options).CreateReadAccessAsync(Reference(), "owner", download);

        var uri = new Uri(result.Url);
        var query = QueryHelpers.ParseQuery(uri.Query);
        Assert.Equal("https", uri.Scheme);
        Assert.Equal("api.cloudinary.com", uri.Host);
        Assert.Equal("/v1_1/test-cloud/raw/download", uri.AbsolutePath);
        Assert.Equal(PublicId(), query["public_id"].ToString());
        Assert.Equal("authenticated", query["type"].ToString());
        Assert.Equal("test-key", query["api_key"].ToString());
        Assert.False(string.IsNullOrWhiteSpace(query["signature"]));
        Assert.Equal(download ? "true" : "false", query["attachment"].ToString());
        Assert.Equal(new DateTimeOffset(Now.AddMinutes(5)).ToUnixTimeSeconds().ToString(), query["expires_at"].ToString());
        Assert.Equal(Now.AddMinutes(5), result.ExpiresAtUtc);
        Assert.Equal(DateTimeKind.Utc, result.ExpiresAtUtc.Kind);
        Assert.True(!query.ContainsKey("format") || string.IsNullOrEmpty(query["format"]));
        Assert.DoesNotContain(options.ApiSecret, result.Url);
        Assert.DoesNotContain("/image/upload/", result.Url);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(300)]
    [InlineData(900)]
    public async Task Access_ShouldRespectBoundedConfiguredLifetime(int seconds)
    {
        var options = ConfiguredOptions();
        options.CvAccessLifetimeSeconds = seconds;
        var result = await Storage(options).CreateReadAccessAsync(Reference(), "owner", false);
        Assert.Equal(Now.AddSeconds(seconds), result.ExpiresAtUtc);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(901)]
    public async Task Access_ShouldRejectInvalidLifetimeInsteadOfFallingBackToIndefiniteAccess(int seconds)
    {
        var options = ConfiguredOptions();
        options.CvAccessLifetimeSeconds = seconds;
        var exception = await Assert.ThrowsAsync<AppException>(() => Storage(options).CreateReadAccessAsync(Reference(), "owner", false));
        Assert.Same(ErrorCode.ProtectedDocumentAccessConfigurationInvalid, exception.ErrorCode);
    }

    [Theory]
    [InlineData("CloudName")]
    [InlineData("ApiKey")]
    [InlineData("ApiSecret")]
    public async Task Access_ShouldRejectMissingCredentials(string missingProperty)
    {
        var options = ConfiguredOptions();
        typeof(CloudinaryCvStorageOptions).GetProperty(missingProperty)!.SetValue(options, " ");
        var exception = await Assert.ThrowsAsync<AppException>(() => Storage(options).CreateReadAccessAsync(Reference(), "owner", false));
        Assert.Same(ErrorCode.ProtectedDocumentStorageNotConfigured, exception.ErrorCode);
    }

    [Theory]
    [InlineData("test/cloud")]
    [InlineData("../cloud")]
    [InlineData("UPPER")]
    [InlineData("cloud?parameter=value")]
    public async Task Access_ShouldRejectUnsafeCloudConfiguration(string cloud)
    {
        var options = ConfiguredOptions();
        options.CloudName = cloud;
        var exception = await Assert.ThrowsAsync<AppException>(() => Storage(options).CreateReadAccessAsync(Reference(), "owner", false));
        Assert.Same(ErrorCode.ProtectedDocumentStorageNotConfigured, exception.ErrorCode);
    }

    public static IEnumerable<object?[]> InvalidReferences()
    {
        yield return [null];
        yield return [""];
        yield return ["https://private.example/cv.pdf"];
        yield return [Reference().Replace("https://", "http://")];
        yield return [Reference().Replace("test-cloud", "other-cloud")];
        yield return [Reference().Replace("raw/authenticated", "raw/upload")];
        yield return [Reference().Replace("raw/authenticated", "raw/private")];
        yield return [Reference().Replace("raw/authenticated", "image/authenticated")];
        yield return ["https://res.cloudinary.com.evil.example/test-cloud/raw/authenticated/" + PublicId()];
        yield return [Reference("another-owner")];
        yield return [Reference() + "?signature=old-signature"];
        yield return [Reference() + "#fragment"];
        yield return [Reference().Replace(FileName, "../" + FileName)];
        yield return [Reference().Replace(FileName, "%2e%2e%2f" + FileName)];
        yield return [Reference().Replace(".pdf", ".docx")];
        yield return [Reference().Replace(FileName, "cv.pdf")];
        yield return [Reference() + "\n"];
        yield return [Reference() + new string('a', 501)];
    }

    [Theory]
    [MemberData(nameof(InvalidReferences))]
    public async Task Access_ShouldRejectUntrustedPublicLegacyOrOtherOwnersReferences(string? reference)
    {
        var exception = await Assert.ThrowsAsync<AppException>(() => Storage(ConfiguredOptions())
            .CreateReadAccessAsync(reference!, "owner", false));
        Assert.Same(ErrorCode.CvStorageReferenceInvalid, exception.ErrorCode);
        Assert.Equal(ErrorType.Conflict, exception.ErrorCode.Type);
    }

    [Fact]
    public async Task Access_ShouldHonourCancellationBeforeReadingConfiguration()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Storage(new()).CreateReadAccessAsync(Reference(), "owner", false, cancellation.Token));
    }

    private static CloudinaryProtectedDocumentStorage Storage(CloudinaryCvStorageOptions options) =>
        new(Options.Create(options), new TestClock());

    private static CloudinaryCvStorageOptions ConfiguredOptions() => new()
    {
        CloudName = "test-cloud", ApiKey = "test-key", ApiSecret = "test-secret-not-for-real-accounts"
    };

    private static string PublicId(string owner = "owner") =>
        "campusjob/cvs/" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(owner))).ToLowerInvariant() + "/" + FileName;

    private static string Reference(string owner = "owner") =>
        "https://res.cloudinary.com/test-cloud/raw/authenticated/" + PublicId(owner);

    private sealed class TestClock : IClock
    {
        public DateTime UtcNow => Now;
    }
}
