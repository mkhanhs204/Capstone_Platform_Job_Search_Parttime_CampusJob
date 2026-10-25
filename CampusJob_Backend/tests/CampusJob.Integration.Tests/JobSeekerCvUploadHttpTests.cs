using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.Commands.UploadCv;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Integration.Tests;

public partial class JobSeekerCommandBindingTests
{
    private static readonly byte[] CvPdf = Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj\n<< /Type /Catalog >>\nendobj\n%%EOF\n");

    [Theory]
    [InlineData(false, ProfileVisibility.Hidden)]
    [InlineData(false, ProfileVisibility.Public)]
    [InlineData(true, ProfileVisibility.Hidden)]
    [InlineData(true, ProfileVisibility.Public)]
    public async Task CvUpload_ShouldCreateOrReplaceAndKeepReadContractsWorking(bool replace, ProfileVisibility visibility)
    {
        SeedPreviewProfile(visibility);
        var oldCv = _store.Profile.JobSeekerCv!;
        var oldReference = oldCv.FileUrl;
        if (!replace) _store.Profile.JobSeekerCv = null;
        var snapshot = new CampusJob.Domain.Entities.Application { CvSnapshotUrl = oldReference };
        _store.Profile.Applications.Add(snapshot);
        using var form = CvForm();
        // Owner input must not be accepted; authentication remains the authority.
        form.Add(new StringContent("another-user"), "jobSeekerId");
        using var response = await _client.PutAsync(ProfilePath + "/cv?userId=another-user", form);

        Assert.Equal(replace ? HttpStatusCode.OK : HttpStatusCode.Created, response.StatusCode);
        if (!replace) Assert.EndsWith(ProfilePath + "/cv", response.Headers.Location!.ToString());
        var dto = await response.Content.ReadFromJsonAsync<CurrentCvDto>();
        var cv = _store.Profile.JobSeekerCv!;
        Assert.Equal(new CurrentCvDto(cv.Id, "CV.PDF", _visibilityClock.UtcNow), dto);
        if (replace) Assert.Same(oldCv, cv);
        Assert.Equal(_cvStorage.UploadedReference, cv.FileUrl);
        Assert.Equal("jobseeker-1", _cvStorage.Owner);
        Assert.Equal(CvPdf, _cvStorage.UploadedBytes);
        Assert.Equal(visibility, _store.Profile.ProfileVisibility);
        Assert.Equal(oldReference, snapshot.CvSnapshotUrl);
        Assert.Empty(_cvStorage.DeletedReferences);
        Assert.DoesNotContain("http", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, _store.SaveCalls);
        Assert.Equal(0, _storage.UploadCalls);

        using var metadata = await _client.GetAsync(ProfilePath + "/cv");
        Assert.Equal(dto, await metadata.Content.ReadFromJsonAsync<CurrentCvDto>());
        using var access = await _client.GetAsync(ProfilePath + "/cv/access?download=true");
        Assert.Equal(HttpStatusCode.OK, access.StatusCode);
        Assert.Equal(cv.FileUrl, _cvStorage.Reference);
        Assert.True(_cvStorage.Download);
    }

    [Theory]
    [InlineData("missing", 2033)]
    [InlineData("empty", 2033)]
    [InlineData("extension", 2036)]
    [InlineData("mime", 2036)]
    [InlineData("signature", 2036)]
    [InlineData("truncated", 2036)]
    [InlineData("large", 2034)]
    public async Task CvUpload_ShouldReturnApplicationErrorsWithoutCloudOrDbWrites(string kind, int code)
    {
        var bytes = kind switch
        {
            "empty" => [],
            "signature" => Encoding.ASCII.GetBytes("This is not a PDF.\n%%EOF\n"),
            "truncated" => Encoding.ASCII.GetBytes("%PDF-1.7\ntruncated"),
            "large" => new byte[UploadCvValidator.MaxFileBytes + 1],
            _ => CvPdf
        };
        using var form = kind == "missing" ? new MultipartFormDataContent() : CvForm(bytes,
            kind == "extension" ? "cv.docx" : "cv.pdf", kind == "mime" ? "application/octet-stream" : "application/pdf");
        if (kind == "missing") form.Add(new StringContent("ignored"), "unrelated");
        using var response = await _client.PutAsync(ProfilePath + "/cv", form);
        Assert.True((await response.Content.ReadAsStringAsync()).Contains("Code"), await response.Content.ReadAsStringAsync());
        await AssertPortfolioErrorAsync(response, 400, code);
        Assert.Equal(0, _cvStorage.UploadCalls);
        Assert.Empty(_cvStorage.DeletedReferences);
        Assert.Equal(0, _store.SaveCalls);
    }

    [Theory]
    [InlineData(TestAnonymousHeader, "true", 401)]
    [InlineData(TestRoleHeader, "RECRUITER", 403)]
    [InlineData(TestRoleHeader, "MANAGER", 403)]
    [InlineData(TestRoleHeader, "ADMIN", 403)]
    public async Task CvUpload_ShouldAuthorizeBeforeDependencies(string header, string value, int status)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, ProfilePath + "/cv");
        request.Headers.Add(header, value);
        using var response = await _client.SendAsync(request);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(0, _store.ReadCalls);
        Assert.Equal(0, _cvStorage.UploadCalls);
        Assert.Equal(0, _store.SaveCalls);
    }

    [Theory]
    [InlineData("none", 401, 1001)]
    [InlineData("another-user", 404, 2001)]
    public async Task CvUpload_ShouldRequireCurrentUsersProfileBeforeUpload(string owner, int status, int code)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, ProfilePath + "/cv") { Content = CvForm() };
        request.Headers.Add(TestUserIdHeader, owner);
        using var response = await _client.SendAsync(request);
        await AssertPortfolioErrorAsync(response, status, code);
        Assert.Equal(0, _cvStorage.UploadCalls);
        Assert.Equal(0, _store.SaveCalls);
    }

    [Fact]
    public async Task CvUpload_ShouldCompensateNewResourceWhenSaveFails()
    {
        _store.SaveException = new InvalidOperationException("Database unavailable");
        using var form = CvForm();
        using var response = await _client.PutAsync(ProfilePath + "/cv", form);
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(1, _cvStorage.UploadCalls);
        Assert.Equal(new[] { _cvStorage.UploadedReference }, _cvStorage.DeletedReferences);
    }

    [Theory]
    [InlineData(8101)]
    [InlineData(8103)]
    public async Task CvUpload_ShouldNotWriteDbOnStorageFailure(int code)
    {
        _cvStorage.Error = new AppException(code == 8101 ? ErrorCode.ProtectedDocumentStorageNotConfigured : ErrorCode.ProtectedDocumentUploadFailed);
        using var form = CvForm();
        using var response = await _client.PutAsync(ProfilePath + "/cv", form);
        await AssertPortfolioErrorAsync(response, 500, code);
        Assert.Equal(0, _store.SaveCalls);
    }

    [Fact]
    public async Task CvUpload_ShouldBoundEntireRequestWithoutCloudOrDbWrites()
    {
        using var form = CvForm(new byte[UploadCvValidator.MaxFileBytes + 128 * 1024]);
        using var request = new HttpRequestMessage(HttpMethod.Put, ProfilePath + "/cv") { Content = form };
        request.Headers.ExpectContinue = true;
        using var response = await _client.SendAsync(request);
        // ASP.NET may turn form-parser size errors into model-state 400; Kestrel can issue 413.
        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.RequestEntityTooLarge });
        Assert.Equal(0, _cvStorage.UploadCalls);
        Assert.Equal(0, _store.SaveCalls);
    }

    [Fact]
    public async Task Swagger_ShouldDescribeCvUploadAsMultipartFileWithoutClientIdentity()
    {
        using var response = await _client.GetAsync("/swagger/v1/swagger.json");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var operation = document.RootElement.GetProperty("paths").GetProperty(ProfilePath + "/cv").GetProperty("put");
        var schema = operation.GetProperty("requestBody").GetProperty("content").GetProperty("multipart/form-data").GetProperty("schema");
        var file = Assert.Single(schema.GetProperty("properties").EnumerateObject());
        Assert.Equal("file", file.Name);
        Assert.Equal("binary", file.Value.GetProperty("format").GetString());
        Assert.True(!operation.TryGetProperty("parameters", out var parameters) || parameters.GetArrayLength() == 0);
        foreach (var status in new[] { "200", "201" })
            Assert.Equal("#/components/schemas/CurrentCvDto", operation.GetProperty("responses").GetProperty(status)
                .GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString());
    }

    private static MultipartFormDataContent CvForm(byte[]? bytes = null, string name = @"C:\fakepath\CV.PDF", string type = "application/pdf")
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes ?? CvPdf);
        file.Headers.ContentType = new MediaTypeHeaderValue(type);
        form.Add(file, "file", name);
        return form;
    }
}
