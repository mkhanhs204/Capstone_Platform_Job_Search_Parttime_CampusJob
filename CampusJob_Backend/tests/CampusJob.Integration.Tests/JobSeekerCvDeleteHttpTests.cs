using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Integration.Tests;

public partial class JobSeekerCommandBindingTests
{
    [Theory]
    [InlineData(ProfileVisibility.Hidden)]
    [InlineData(ProfileVisibility.Public)]
    public async Task CvDelete_ShouldReturn204AndNullifyCvAndPreserveOtherProfileAndSnapshot(ProfileVisibility visibility)
    {
        SeedPreviewProfile(visibility);
        var oldCv = _store.Profile.JobSeekerCv!;
        var oldReference = oldCv.FileUrl;
        var snapshot = new CampusJob.Domain.Entities.Application { CvSnapshotUrl = oldReference };
        _store.Profile.Applications.Add(snapshot);

        using var request = new HttpRequestMessage(HttpMethod.Delete, ProfilePath + "/cv?userId=ignored&jobSeekerId=ignored");
        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(string.IsNullOrEmpty(body), "Expected empty response body for 204 NoContent");
        Assert.Null(_store.Profile.JobSeekerCv);
        Assert.Equal("Existing introduction", _store.Profile.SelfIntroduction);
        Assert.Equal(visibility, _store.Profile.ProfileVisibility);
        Assert.Equal(oldReference, snapshot.CvSnapshotUrl);
        Assert.Empty(_cvStorage.DeletedReferences);
        Assert.Empty(_storage.DeletedUrls);

        // Subsequent GET metadata should return 404 with code 2031
        using var getCvResponse = await _client.GetAsync(ProfilePath + "/cv");
        Assert.Equal(HttpStatusCode.NotFound, getCvResponse.StatusCode);
        await AssertPortfolioErrorAsync(getCvResponse, 404, 2031);

        // Subsequent GET access should return 404 with code 2031
        using var getAccessResponse = await _client.GetAsync(ProfilePath + "/cv/access");
        Assert.Equal(HttpStatusCode.NotFound, getAccessResponse.StatusCode);
        await AssertPortfolioErrorAsync(getAccessResponse, 404, 2031);

        // Subsequent GET profile workspace should have currentCv == null
        using var workspaceResponse = await _client.GetAsync(ProfilePath);
        Assert.Equal(HttpStatusCode.OK, workspaceResponse.StatusCode);
        var workspace = await workspaceResponse.Content.ReadFromJsonAsync<ProfileWorkspaceDto>();
        Assert.NotNull(workspace);
        Assert.Null(workspace.CurrentCv);
    }

    [Fact]
    public async Task CvDelete_WhenNoCv_ShouldReturn404_Code2031()
    {
        _store.Profile.JobSeekerCv = null;

        using var response = await _client.DeleteAsync(ProfilePath + "/cv");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertPortfolioErrorAsync(response, 404, 2031);
        Assert.Empty(_cvStorage.DeletedReferences);
        Assert.Empty(_storage.DeletedUrls);
    }

    [Fact]
    public async Task CvDelete_RepeatedCall_ShouldReturn404_Code2031()
    {
        SeedPreviewProfile(ProfileVisibility.Public);

        using var firstResponse = await _client.DeleteAsync(ProfilePath + "/cv");
        Assert.Equal(HttpStatusCode.NoContent, firstResponse.StatusCode);

        using var secondResponse = await _client.DeleteAsync(ProfilePath + "/cv");
        Assert.Equal(HttpStatusCode.NotFound, secondResponse.StatusCode);
        await AssertPortfolioErrorAsync(secondResponse, 404, 2031);
    }

    [Theory]
    [InlineData(TestAnonymousHeader, "true", 401)]
    [InlineData(TestRoleHeader, "RECRUITER", 403)]
    [InlineData(TestRoleHeader, "MANAGER", 403)]
    [InlineData(TestRoleHeader, "ADMIN", 403)]
    public async Task CvDelete_ShouldAuthorizeBeforeDependencies(string header, string value, int status)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, ProfilePath + "/cv");
        request.Headers.Add(header, value);

        using var response = await _client.SendAsync(request);

        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(0, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Empty(_cvStorage.DeletedReferences);
    }

    [Fact]
    public async Task CvDelete_SwaggerSchema_ShouldMatchExpectedContract()
    {
        using var response = await _client.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        var operation = root.GetProperty("paths").GetProperty(ProfilePath + "/cv").GetProperty("delete");

        Assert.False(operation.TryGetProperty("requestBody", out _));
        Assert.True(!operation.TryGetProperty("parameters", out var parameters) || parameters.GetArrayLength() == 0);
        Assert.True(operation.GetProperty("responses").TryGetProperty("204", out _));
    }

    [Fact]
    public async Task CvDelete_ThenUploadNewCv_ShouldReturn201Created()
    {
        SeedPreviewProfile(ProfileVisibility.Public);

        using var deleteResponse = await _client.DeleteAsync(ProfilePath + "/cv");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        using var form = CvForm();
        using var uploadResponse = await _client.PutAsync(ProfilePath + "/cv", form);

        Assert.Equal(HttpStatusCode.Created, uploadResponse.StatusCode);
        var dto = await uploadResponse.Content.ReadFromJsonAsync<CurrentCvDto>();
        Assert.NotNull(dto);
        Assert.NotNull(_store.Profile.JobSeekerCv);
    }
}
