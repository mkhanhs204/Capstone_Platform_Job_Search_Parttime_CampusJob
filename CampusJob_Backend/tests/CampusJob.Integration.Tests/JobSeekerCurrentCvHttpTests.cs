using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Integration.Tests;

public partial class JobSeekerCommandBindingTests
{
    private readonly CvTestStorage _cvStorage = new();

    [Theory]
    [InlineData(ProfileVisibility.Hidden)]
    [InlineData(ProfileVisibility.Public)]
    public async Task CurrentCv_MetadataShouldBeOwnerOnlyAndNotExposeStoredOrSignedUrl(ProfileVisibility visibility)
    {
        SeedPreviewProfile(visibility);
        var cv = _store.Profile.JobSeekerCv!;
        using var response = await _client.GetAsync(ProfilePath + "/cv?userId=another-user&jobSeekerId=another-user");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var metadata = await response.Content.ReadFromJsonAsync<CurrentCvDto>();
        Assert.Equal(new CurrentCvDto(cv.Id, cv.OriginalFileName, cv.UploadedAtUtc), metadata);
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        Assert.Equal(new[] { "id", "originalFileName", "uploadedAtUtc" }, document.RootElement.EnumerateObject().Select(property => property.Name).Order());
        Assert.DoesNotContain(cv.FileUrl, json);
        Assert.Equal(0, _cvStorage.Calls);
        Assert.Equal(1, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(visibility, _store.Profile.ProfileVisibility);
        Assert.Same(cv, _store.Profile.JobSeekerCv);
    }

    [Theory]
    [InlineData("", false, ProfileVisibility.Hidden)]
    [InlineData("?download=false", false, ProfileVisibility.Public)]
    [InlineData("?download=true", true, ProfileVisibility.Hidden)]
    [InlineData("?download=true&userId=another-user&fileUrl=https://evil.example/file", true, ProfileVisibility.Public)]
    public async Task CurrentCv_AccessShouldPassOnlyStoredReferenceAndAuthenticatedOwner(string query, bool download, ProfileVisibility visibility)
    {
        SeedPreviewProfile(visibility);
        var cv = _store.Profile.JobSeekerCv!;
        using var response = await _client.GetAsync(ProfilePath + "/cv/access" + query);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var result = await response.Content.ReadFromJsonAsync<CvAccessDto>();
        Assert.Equal(new CvAccessDto(_cvStorage.Access.Url, _cvStorage.Access.ExpiresAtUtc), result);
        Assert.Equal(cv.FileUrl, _cvStorage.Reference);
        Assert.Equal("jobseeker-1", _cvStorage.Owner);
        Assert.Equal(download, _cvStorage.Download);
        Assert.Equal(1, _cvStorage.Calls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(visibility, _store.Profile.ProfileVisibility);
        Assert.Equal(0, _storage.UploadCalls);
        Assert.Empty(_storage.DeletedUrls);
        Assert.Equal(cv.FileUrl, _store.Profile.JobSeekerCv!.FileUrl);
    }

    [Theory]
    [InlineData("/cv")]
    [InlineData("/cv/access")]
    public async Task CurrentCv_ShouldReturn2031WhenNoCvWithoutStorageCalls(string path)
    {
        using var response = await _client.GetAsync(ProfilePath + path);
        await AssertPortfolioErrorAsync(response, 404, 2031);
        Assert.Equal(0, _cvStorage.Calls);
        Assert.Equal(0, _store.SaveCalls);
    }

    [Theory]
    [InlineData("/cv", "none", 401, 1001, 0)]
    [InlineData("/cv/access", "none", 401, 1001, 0)]
    [InlineData("/cv", "another-user", 404, 2001, 1)]
    [InlineData("/cv/access", "another-user", 404, 2001, 1)]
    public async Task CurrentCv_ShouldRequireCurrentUsersProfile(string path, string userId, int status, int code, int reads)
    {
        SeedPreviewProfile(ProfileVisibility.Hidden);
        using var request = new HttpRequestMessage(HttpMethod.Get, ProfilePath + path + "?userId=jobseeker-1");
        request.Headers.Add(TestUserIdHeader, userId);
        using var response = await _client.SendAsync(request);
        await AssertPortfolioErrorAsync(response, status, code);
        Assert.Equal(reads, _store.ReadCalls);
        Assert.Equal(0, _cvStorage.Calls);
        Assert.Equal(0, _store.SaveCalls);
    }

    [Theory]
    [InlineData("/cv", TestAnonymousHeader, "true", 401)]
    [InlineData("/cv/access", TestAnonymousHeader, "true", 401)]
    [InlineData("/cv", TestRoleHeader, "RECRUITER", 403)]
    [InlineData("/cv/access", TestRoleHeader, "RECRUITER", 403)]
    [InlineData("/cv", TestRoleHeader, "MANAGER", 403)]
    [InlineData("/cv/access", TestRoleHeader, "MANAGER", 403)]
    [InlineData("/cv", TestRoleHeader, "ADMIN", 403)]
    [InlineData("/cv/access", TestRoleHeader, "ADMIN", 403)]
    public async Task CurrentCv_ShouldAuthorizeBeforePersistenceAndStorage(string path, string header, string value, int status)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ProfilePath + path);
        request.Headers.Add(header, value);
        using var response = await _client.SendAsync(request);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(0, _store.ReadCalls);
        Assert.Equal(0, _cvStorage.Calls);
        Assert.Equal(0, _store.SaveCalls);
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("1")]
    public async Task CurrentCv_AccessShouldRejectInvalidDownloadFlagBeforeHandler(string value)
    {
        using var response = await _client.GetAsync(ProfilePath + "/cv/access?download=" + value);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, _store.ReadCalls);
        Assert.Equal(0, _cvStorage.Calls);
    }

    [Theory]
    [InlineData(2032, 409)]
    [InlineData(8101, 500)]
    [InlineData(8102, 500)]
    public async Task CurrentCv_AccessShouldExposeSafeErrorCodeWithoutProviderSecrets(int code, int status)
    {
        SeedPreviewProfile(ProfileVisibility.Hidden);
        var error = code == 2032 ? ErrorCode.CvStorageReferenceInvalid : code == 8101
            ? ErrorCode.ProtectedDocumentStorageNotConfigured : ErrorCode.ProtectedDocumentAccessConfigurationInvalid;
        _cvStorage.Error = new AppException(error);
        using var response = await _client.GetAsync(ProfilePath + "/cv/access");
        await AssertPortfolioErrorAsync(response, status, code);
        if (status == 500)
        {
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("An unexpected error occurred.", document.RootElement.GetProperty("Detail").GetString());
        }
        Assert.Equal(0, _store.SaveCalls);
    }

    [Theory]
    [InlineData("/cv", "CurrentCvDto", false)]
    [InlineData("/cv/access", "CvAccessDto", true)]
    public async Task Swagger_ShouldDescribeCvReadContractsWithoutIdentityOrFileUrlInputs(string path, string schemaName, bool hasDownload)
    {
        using var response = await _client.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        var operation = root.GetProperty("paths").GetProperty(ProfilePath + path).GetProperty("get");
        Assert.False(operation.TryGetProperty("requestBody", out _));
        Assert.Equal($"#/components/schemas/{schemaName}", operation.GetProperty("responses").GetProperty("200")
            .GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString());
        if (hasDownload)
        {
            var parameter = Assert.Single(operation.GetProperty("parameters").EnumerateArray());
            Assert.Equal("download", parameter.GetProperty("name").GetString());
            Assert.Equal("query", parameter.GetProperty("in").GetString());
            Assert.Equal("boolean", parameter.GetProperty("schema").GetProperty("type").GetString());
        }
        else
            Assert.True(!operation.TryGetProperty("parameters", out var parameters) || parameters.GetArrayLength() == 0);
        var propertyNames = root.GetProperty("components").GetProperty("schemas").GetProperty(schemaName)
            .GetProperty("properties").EnumerateObject().Select(property => property.Name).Order();
        Assert.Equal(hasDownload ? new[] { "accessUrl", "expiresAtUtc" } : new[] { "id", "originalFileName", "uploadedAtUtc" }, propertyNames);
    }

    private sealed class CvTestStorage : IProtectedDocumentStorage
    {
        public int UploadCalls { get; private set; }
        public string UploadedReference { get; } = "https://protected.example/new-immutable-cv.pdf";
        public List<string> DeletedReferences { get; } = [];
        public byte[]? UploadedBytes { get; private set; }
        public async Task<string> UploadPdfAsync(Stream content, string ownerId, CancellationToken cancellationToken = default)
        {
            UploadCalls++;
            Owner = ownerId;
            if (Error is not null) throw Error;
            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, cancellationToken);
            UploadedBytes = buffer.ToArray();
            return UploadedReference;
        }
        public Task DeleteUncommittedAsync(string resourceReference, string ownerId, CancellationToken cancellationToken = default)
        {
            DeletedReferences.Add(resourceReference);
            return Task.CompletedTask;
        }
        public ProtectedDocumentAccess Access { get; } = new("https://protected.example/short-lived-cv", new DateTime(2026, 10, 24, 10, 5, 0, DateTimeKind.Utc));
        public int Calls { get; private set; }
        public string? Reference { get; private set; }
        public string? Owner { get; private set; }
        public bool Download { get; private set; }
        public Exception? Error { get; set; }
        public Task<ProtectedDocumentAccess> CreateReadAccessAsync(string resourceReference, string ownerId, bool download, CancellationToken cancellationToken = default)
        {
            Calls++;
            Reference = resourceReference;
            Owner = ownerId;
            Download = download;
            return Error is null ? Task.FromResult(Access) : Task.FromException<ProtectedDocumentAccess>(Error);
        }
    }
}
