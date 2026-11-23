using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;

namespace CampusJob.Integration.Tests;

public partial class JobSeekerCommandBindingTests
{
    [Theory]
    [InlineData(ProfileVisibility.Hidden)]
    [InlineData(ProfileVisibility.Public)]
    public async Task Preview_ShouldReturnOnlyApprovedFields_ForCurrentOwnerWithoutSaving(ProfileVisibility visibility)
    {
        SeedPreviewProfile(visibility);
        var publishedAt = _store.Profile.PublishedAtUtc;

        using var response = await _client.GetAsync(ProfilePath + "/preview?userId=another-user&jobSeekerId=another-user");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        var preview = JsonSerializer.Deserialize<PublicProfilePreviewDto>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.NotNull(preview);
        Assert.Equal("Student", preview.DisplayName);
        Assert.Equal("https://example.com/avatar.jpg", preview.AvatarUrl);
        Assert.Equal("Existing introduction", preview.SelfIntroduction);
        Assert.Equal(new[] {
            new ProfileSkillDto(1, "Communication", null),
            new ProfileSkillDto(2, "Teamwork", ProficiencyLevel.Advanced)
        }, preview.Skills);
        Assert.Equal(new long[] { 2, 1 }, preview.PortfolioMedia.Select(media => media.Id));
        Assert.Equal("Barista", Assert.Single(preview.WorkExperiences).Role);

        using var document = JsonDocument.Parse(json);
        Assert.Equal(new[] { "avatarUrl", "displayName", "portfolioMedia", "selfIntroduction", "skills", "workExperiences" },
            document.RootElement.EnumerateObject().Select(property => property.Name).Order());
        var experienceJson = document.RootElement.GetProperty("workExperiences")[0];
        Assert.False(experienceJson.TryGetProperty("version", out _));
        Assert.False(experienceJson.TryGetProperty("createdAtUtc", out _));
        Assert.False(experienceJson.TryGetProperty("jobSeekerId", out _));
        foreach (var secret in new[] { "private@example.com", "private-password-hash", "private-username", "private-phone",
                     "private-street-address", "105.8123", "21.0123", "private-cv.pdf", "https://private.example/cv.pdf" })
            Assert.DoesNotContain(secret, json);

        Assert.Equal(visibility, _store.Profile.ProfileVisibility);
        Assert.Equal(publishedAt, _store.Profile.PublishedAtUtc);
        Assert.Equal(new long[] { 2, 1 }, _store.Profile.JobSeekerSkills.Select(skill => skill.SkillId));
        Assert.Equal(new long[] { 1, 2 }, _store.Profile.JobSeekerPortfolioMedia.Select(media => media.Id));
        Assert.Equal("https://private.example/cv.pdf", _store.Profile.JobSeekerCv!.FileUrl);
        Assert.Equal(1, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(0, _storage.UploadCalls);
        Assert.Empty(_storage.DeletedUrls);
    }

    [Fact]
    public async Task Preview_ShouldReturnEmptySectionsWithoutRequiringCvSkillsOrLocation()
    {
        _store.Profile.User = new User();
        _store.Profile.SelfIntroduction = null;
        _store.Profile.JobSeekerPortfolioMedia.Clear();

        using var response = await _client.GetAsync(ProfilePath + "/preview");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var preview = await response.Content.ReadFromJsonAsync<PublicProfilePreviewDto>();
        Assert.NotNull(preview);
        Assert.Null(preview.DisplayName);
        Assert.Null(preview.AvatarUrl);
        Assert.Null(preview.SelfIntroduction);
        Assert.Empty(preview.Skills);
        Assert.Empty(preview.PortfolioMedia);
        Assert.Empty(preview.WorkExperiences);
        Assert.Equal(ProfileVisibility.Hidden, _store.Profile.ProfileVisibility);
        Assert.Null(_store.Profile.PublishedAtUtc);
        Assert.Equal(0, _store.SaveCalls);
    }

    [Theory]
    [InlineData(TestAnonymousHeader, "true", 401)]
    [InlineData(TestRoleHeader, "RECRUITER", 403)]
    [InlineData(TestRoleHeader, "MANAGER", 403)]
    [InlineData(TestRoleHeader, "ADMIN", 403)]
    public async Task Preview_ShouldRejectGuestAndOtherRolesBeforeReading(string header, string value, int status)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ProfilePath + "/preview");
        request.Headers.Add(header, value);

        using var response = await _client.SendAsync(request);

        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(0, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
    }

    [Theory]
    [InlineData("none", 401, 1001, 0)]
    [InlineData("another-user", 404, 2001, 1)]
    public async Task Preview_ShouldRequireAuthenticatedOwnersProfile(string userId, int status, int code, int reads)
    {
        SeedPreviewProfile(ProfileVisibility.Hidden);
        using var request = new HttpRequestMessage(HttpMethod.Get, ProfilePath + "/preview?userId=jobseeker-1");
        request.Headers.Add(TestUserIdHeader, userId);

        using var response = await _client.SendAsync(request);

        await AssertPortfolioErrorAsync(response, status, code);
        Assert.Equal(reads, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(ProfileVisibility.Hidden, _store.Profile.ProfileVisibility);
    }

    [Fact]
    public async Task Preview_ShouldReadSavedChangesWithoutAcceptingUnsavedQueryValuesOrPublishing()
    {
        _store.Profile.User = new User { FullName = "Student" };
        using var before = await _client.GetAsync(ProfilePath + "/preview");
        Assert.Equal("Existing introduction", (await before.Content.ReadFromJsonAsync<PublicProfilePreviewDto>())!.SelfIntroduction);

        using var update = await _client.PutAsJsonAsync(ProfilePath + "/self-introduction", new { selfIntroduction = "Saved introduction" });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var saveCalls = _store.SaveCalls;

        using var after = await _client.GetAsync(ProfilePath + "/preview?selfIntroduction=Unsaved%20introduction");

        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        Assert.Equal("Saved introduction", (await after.Content.ReadFromJsonAsync<PublicProfilePreviewDto>())!.SelfIntroduction);
        Assert.Equal(1, saveCalls);
        Assert.Equal(saveCalls, _store.SaveCalls);
        Assert.Equal(ProfileVisibility.Hidden, _store.Profile.ProfileVisibility);
        Assert.Null(_store.Profile.PublishedAtUtc);
    }

    [Fact]
    public async Task Swagger_ShouldDescribeProtectedPreviewWithoutWorkspaceOrCvFields()
    {
        using var response = await _client.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        var operation = root.GetProperty("paths").GetProperty(ProfilePath + "/preview").GetProperty("get");
        Assert.Equal(new[] { 200, 401, 403, 404 }, operation.GetProperty("responses")
            .EnumerateObject().Select(property => int.Parse(property.Name)).Order());
        Assert.False(operation.TryGetProperty("requestBody", out _));
        Assert.True(!operation.TryGetProperty("parameters", out var parameters) || parameters.GetArrayLength() == 0);
        Assert.Equal("#/components/schemas/PublicProfilePreviewDto", operation.GetProperty("responses").GetProperty("200")
            .GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString());
        var properties = root.GetProperty("components").GetProperty("schemas").GetProperty("PublicProfilePreviewDto").GetProperty("properties");
        Assert.Equal(new[] { "avatarUrl", "displayName", "portfolioMedia", "selfIntroduction", "skills", "workExperiences" },
            properties.EnumerateObject().Select(property => property.Name).Order());
    }

    private void SeedPreviewProfile(ProfileVisibility visibility)
    {
        _store.Profile.ProfileVisibility = visibility;
        _store.Profile.PublishedAtUtc = new DateTime(2026, 10, 24, 8, 0, 0, DateTimeKind.Utc);
        _store.Profile.User = new User
        {
            Id = _store.Profile.Id, FullName = "Student", AvatarUrl = "https://example.com/avatar.jpg",
            Username = "private-username", Email = "private@example.com", PasswordHash = "private-password-hash",
            PhoneNumber = "private-phone", DateOfBirth = new DateOnly(2000, 1, 2)
        };
        _store.Profile.Address = "private-street-address";
        _store.Profile.Location = new Point(105.8123, 21.0123) { SRID = 4326 };
        _store.Profile.JobSeekerCv = new JobSeekerCv
        {
            Id = 5, JobSeekerId = _store.Profile.Id, FileUrl = "https://private.example/cv.pdf",
            OriginalFileName = "private-cv.pdf"
        };
        _store.Profile.WorkExperiences.Add(JobSeekerWorkExperience.Create(_store.Profile.Id, "Barista", "Cafe",
            EmploymentType.PartTime, new DateOnly(2025, 1, 1), null, true, "Weekends", null,
            new DateTime(2026, 11, 10, 10, 0, 0, DateTimeKind.Utc)));
        _store.Profile.JobSeekerSkills.Add(new JobSeekerSkill
        {
            JobSeekerId = _store.Profile.Id, SkillId = 2, ProficiencyLevel = ProficiencyLevel.Advanced,
            Skill = new Skill { Id = 2, Name = "Teamwork" }
        });
        _store.Profile.JobSeekerSkills.Add(new JobSeekerSkill
        {
            JobSeekerId = _store.Profile.Id, SkillId = 1, Skill = new Skill { Id = 1, Name = "Communication" }
        });
        _store.Profile.JobSeekerPortfolioMedia.Single(media => media.Id == 1).DisplayOrder = 1;
        _store.Profile.JobSeekerPortfolioMedia.Single(media => media.Id == 2).DisplayOrder = 0;
    }
}
