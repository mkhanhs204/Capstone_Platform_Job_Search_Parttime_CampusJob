using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusJob.Domain.Enums;

namespace CampusJob.Integration.Tests;

public partial class JobSeekerCommandBindingTests
{
    [Theory]
    [InlineData(ProfileVisibility.Hidden)]
    [InlineData(ProfileVisibility.Public)]
    public async Task DeferredVisibility_LegacyUpdateCannotChangeProfileAndOwnerReadContractsRemainAvailable(ProfileVisibility legacyVisibility)
    {
        SeedPreviewProfile(legacyVisibility);
        var legacyTime = _store.Profile.PublishedAtUtc;
        using var response = await _client.PutAsJsonAsync(ProfilePath + "/visibility", new { profileVisibility = legacyVisibility == ProfileVisibility.Hidden ? 0 : 1 });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(legacyVisibility, _store.Profile.ProfileVisibility);
        Assert.Equal(legacyTime, _store.Profile.PublishedAtUtc);

        using var workspace = await _client.GetAsync(ProfilePath);
        Assert.Equal(HttpStatusCode.OK, workspace.StatusCode);
        using var workspaceJson = JsonDocument.Parse(await workspace.Content.ReadAsStringAsync());
        Assert.Equal("Existing introduction", workspaceJson.RootElement.GetProperty("selfIntroduction").GetString());
        Assert.False(workspaceJson.RootElement.TryGetProperty("profileVisibility", out _));
        Assert.False(workspaceJson.RootElement.TryGetProperty("publishedAtUtc", out _));
        Assert.NotEqual(JsonValueKind.Null, workspaceJson.RootElement.GetProperty("currentCv").ValueKind);

        using var preview = await _client.GetAsync(ProfilePath + "/preview");
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(legacyVisibility, _store.Profile.ProfileVisibility);
        Assert.Equal(legacyTime, _store.Profile.PublishedAtUtc);
    }

    [Fact]
    public async Task DeferredVisibility_IsAbsentFromSwaggerWithoutRemovingProfileWorkspaceAndPreview()
    {
        using var response = await _client.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = document.RootElement.GetProperty("paths");
        Assert.False(paths.TryGetProperty(ProfilePath + "/visibility", out _));
        Assert.True(paths.GetProperty(ProfilePath).TryGetProperty("get", out _));
        Assert.True(paths.GetProperty(ProfilePath + "/preview").TryGetProperty("get", out _));
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
        Assert.False(schemas.TryGetProperty("UpdateProfileVisibilityCommand", out _));
        Assert.False(schemas.TryGetProperty("ProfileVisibilityDto", out _));
        var workspace = schemas.GetProperty("ProfileWorkspaceDto").GetProperty("properties");
        Assert.False(workspace.TryGetProperty("profileVisibility", out _));
        Assert.False(workspace.TryGetProperty("publishedAtUtc", out _));
    }
}
