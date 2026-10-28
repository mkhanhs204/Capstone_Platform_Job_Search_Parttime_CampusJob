using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Integration.Tests;

public partial class JobSeekerCommandBindingTests
{
    private readonly ProfileVisibilityTestClock _visibilityClock = new();

    [Theory]
    [InlineData(1, 0, false)]
    [InlineData(1, 0, true)]
    [InlineData(0, 1, false)]
    [InlineData(0, 1, true)]
    [InlineData(0, 0, false)]
    [InlineData(0, 0, true)]
    [InlineData(1, 1, false)]
    [InlineData(1, 1, true)]
    public async Task Visibility_ShouldChangeOnlyOwnersState_AndPreserveOtherProfileData(
        int initial, int requested, bool previouslyPublished)
    {
        SeedPreviewProfile((ProfileVisibility)initial);
        DateTime? previous = previouslyPublished ? _visibilityClock.UtcNow.AddDays(-1) : null;
        _store.Profile.PublishedAtUtc = previous;
        var cv = _store.Profile.JobSeekerCv;
        var skills = _store.Profile.JobSeekerSkills.ToArray();
        var portfolio = _store.Profile.JobSeekerPortfolioMedia.ToArray();

        using var response = await _client.PutAsJsonAsync(ProfilePath + "/visibility?userId=another-user", new
        {
            profileVisibility = requested, jobSeekerId = "another-user",
            publishedAtUtc = "2000-01-01T00:00:00Z"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var changed = initial != requested;
        var expectedTime = changed && requested == 0 ? _visibilityClock.UtcNow : previous;
        var result = await response.Content.ReadFromJsonAsync<ProfileVisibilityDto>();
        Assert.Equal(new ProfileVisibilityDto((ProfileVisibility)requested, expectedTime), result);
        Assert.Equal(changed ? 1 : 0, _store.SaveCalls);
        Assert.Equal(1, _store.ReadCalls);
        Assert.Equal("Existing introduction", _store.Profile.SelfIntroduction);
        Assert.Same(cv, _store.Profile.JobSeekerCv);
        Assert.Equal(skills, _store.Profile.JobSeekerSkills);
        Assert.Equal(portfolio, _store.Profile.JobSeekerPortfolioMedia);
        Assert.Equal("private-street-address", _store.Profile.Address);
        Assert.Equal(0, _storage.UploadCalls);
        Assert.Empty(_storage.DeletedUrls);

        using var profileResponse = await _client.GetAsync(ProfilePath);
        profileResponse.EnsureSuccessStatusCode();
        var profile = await profileResponse.Content.ReadFromJsonAsync<ProfileWorkspaceDto>();
        Assert.Equal((ProfileVisibility)requested, profile!.ProfileVisibility);
        Assert.Equal(expectedTime, profile.PublishedAtUtc);
        Assert.Equal(changed ? 1 : 0, _store.SaveCalls);
    }

    [Fact]
    public async Task Visibility_ShouldPreserveTimeForRetries_AndRefreshOnlyOnRepublish()
    {
        SeedPreviewProfile(ProfileVisibility.Hidden);
        _store.Profile.PublishedAtUtc = null;
        var firstTime = _visibilityClock.UtcNow;

        using var published = await PutVisibilityJsonAsync("{\"profileVisibility\":0}");
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        Assert.Equal(firstTime, _store.Profile.PublishedAtUtc);
        Assert.Equal(1, _store.SaveCalls);

        _visibilityClock.UtcNow = firstTime.AddHours(1);
        using var retry = await PutVisibilityJsonAsync("{\"profileVisibility\":0}");
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(firstTime, _store.Profile.PublishedAtUtc);
        Assert.Equal(1, _store.SaveCalls);

        using var hidden = await PutVisibilityJsonAsync("{\"profileVisibility\":1}");
        Assert.Equal(HttpStatusCode.OK, hidden.StatusCode);
        Assert.Equal(firstTime, _store.Profile.PublishedAtUtc);
        Assert.Equal(2, _store.SaveCalls);
        using var hideRetry = await PutVisibilityJsonAsync("{\"profileVisibility\":1}");
        Assert.Equal(HttpStatusCode.OK, hideRetry.StatusCode);
        Assert.Equal(2, _store.SaveCalls);

        // Hide does not remove the owner's right to preview.
        using var preview = await _client.GetAsync(ProfilePath + "/preview");
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.Equal(2, _store.SaveCalls);

        _visibilityClock.UtcNow = firstTime.AddHours(2);
        using var republished = await PutVisibilityJsonAsync("{\"profileVisibility\":0}");
        Assert.Equal(HttpStatusCode.OK, republished.StatusCode);
        Assert.Equal(_visibilityClock.UtcNow, _store.Profile.PublishedAtUtc);
        Assert.Equal(3, _store.SaveCalls);
    }

    [Fact]
    public async Task Visibility_ShouldAllowPublishingWithoutOptionalProfileSections()
    {
        _store.Profile.User = new User();
        _store.Profile.SelfIntroduction = null;
        _store.Profile.JobSeekerPortfolioMedia.Clear();

        using var response = await PutVisibilityJsonAsync("{\"profileVisibility\":0}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ProfileVisibility.Public, _store.Profile.ProfileVisibility);
        Assert.Equal(1, _store.SaveCalls);
    }

    [Theory]
    [InlineData("{\"profileVisibility\":null}", 2029)]
    [InlineData("{\"profileVisibility\":-1}", 2030)]
    [InlineData("{\"profileVisibility\":2}", 2030)]
    public async Task Visibility_ShouldReturnBusinessErrorsBeforeReadingOrSaving(string json, int code)
    {
        using var response = await PutVisibilityJsonAsync(json);

        await AssertPortfolioErrorAsync(response, 400, code);
        Assert.Equal(0, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(ProfileVisibility.Hidden, _store.Profile.ProfileVisibility);
        Assert.Null(_store.Profile.PublishedAtUtc);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"jobSeekerId\":\"jobseeker-1\"}")]
    [InlineData("{\"profileVisibility\":\"PUBLIC\"}")]
    [InlineData("{\"profileVisibility\":true}")]
    [InlineData("{\"profileVisibility\":0.5}")]
    [InlineData("{")]
    public async Task Visibility_ShouldNotPublishFromMissingOrMalformedInput(string json)
    {
        using var response = await PutVisibilityJsonAsync(json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(ProfileVisibility.Hidden, _store.Profile.ProfileVisibility);
        Assert.Null(_store.Profile.PublishedAtUtc);
    }

    [Theory]
    [InlineData(TestAnonymousHeader, "true", 401)]
    [InlineData(TestRoleHeader, "RECRUITER", 403)]
    [InlineData(TestRoleHeader, "MANAGER", 403)]
    [InlineData(TestRoleHeader, "ADMIN", 403)]
    public async Task Visibility_ShouldRejectGuestAndOtherRolesBeforeReading(string header, string value, int status)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, ProfilePath + "/visibility")
        {
            Content = new StringContent("{\"profileVisibility\":0}", Encoding.UTF8, "application/json")
        };
        request.Headers.Add(header, value);
        using var response = await _client.SendAsync(request);

        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(0, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(ProfileVisibility.Hidden, _store.Profile.ProfileVisibility);
    }

    [Theory]
    [InlineData("none", 401, 1001, 0)]
    [InlineData("another-user", 404, 2001, 1)]
    public async Task Visibility_ShouldRequireAuthenticatedOwnersProfile(string userId, int status, int code, int reads)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, ProfilePath + "/visibility?userId=jobseeker-1")
        {
            Content = new StringContent("{\"profileVisibility\":0}", Encoding.UTF8, "application/json")
        };
        request.Headers.Add(TestUserIdHeader, userId);
        using var response = await _client.SendAsync(request);

        await AssertPortfolioErrorAsync(response, status, code);
        Assert.Equal(reads, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(ProfileVisibility.Hidden, _store.Profile.ProfileVisibility);
    }

    [Fact]
    public async Task Visibility_ShouldNotReturnSuccessWhenSaveFails()
    {
        _store.SaveException = new InvalidOperationException("Database unavailable");
        using var response = await PutVisibilityJsonAsync("{\"profileVisibility\":0}");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(1, _store.SaveCalls);
    }

    [Fact]
    public async Task Swagger_ShouldRequireExplicitVisibilityAndDescribeResponse()
    {
        using var response = await _client.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        var operation = root.GetProperty("paths").GetProperty(ProfilePath + "/visibility").GetProperty("put");
        Assert.Equal(new[] { 200, 400, 401, 403, 404 }, operation.GetProperty("responses")
            .EnumerateObject().Select(property => int.Parse(property.Name)).Order());
        Assert.Equal("#/components/schemas/UpdateProfileVisibilityCommand", operation.GetProperty("requestBody")
            .GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString());
        var schemas = root.GetProperty("components").GetProperty("schemas");
        var command = schemas.GetProperty("UpdateProfileVisibilityCommand");
        Assert.Contains("profileVisibility", command.GetProperty("required").EnumerateArray().Select(value => value.GetString()));
        var property = command.GetProperty("properties").GetProperty("profileVisibility");
        Assert.True(!property.TryGetProperty("nullable", out var nullable) || !nullable.GetBoolean());
        Assert.Equal("#/components/schemas/ProfileVisibilityDto", operation.GetProperty("responses").GetProperty("200")
            .GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString());
        Assert.Equal(new[] { "profileVisibility", "publishedAtUtc" }, schemas.GetProperty("ProfileVisibilityDto")
            .GetProperty("properties").EnumerateObject().Select(property => property.Name).Order());
    }

    private Task<HttpResponseMessage> PutVisibilityJsonAsync(string json) =>
        _client.PutAsync(ProfilePath + "/visibility", new StringContent(json, Encoding.UTF8, "application/json"));

    private sealed class ProfileVisibilityTestClock : IClock
    {
        public DateTime UtcNow { get; set; } = new(2026, 10, 24, 10, 0, 0, DateTimeKind.Utc);
    }
}
