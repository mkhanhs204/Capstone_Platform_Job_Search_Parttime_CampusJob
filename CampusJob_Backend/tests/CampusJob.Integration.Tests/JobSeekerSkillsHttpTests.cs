using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;

namespace CampusJob.Integration.Tests;

public partial class JobSeekerCommandBindingTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Skills_ShouldReplaceSelection_AndBeVisibleInProfile(int? level)
    {
        SeedProfileSkills();
        var retained = _store.Profile.JobSeekerSkills.Single(skill => skill.SkillId == 2);
        var body = new
        {
            // Client-supplied identity is ignored; ownership is always taken from authentication.
            jobSeekerId = "another-user",
            skills = new[] { new { skillId = 2, proficiencyLevel = level }, new { skillId = 3, proficiencyLevel = (int?)null } }
        };

        using var response = await _client.PutAsJsonAsync(ProfilePath + "/skills?userId=another-user", body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var skills = await response.Content.ReadFromJsonAsync<ProfileSkillDto[]>();
        Assert.Equal(new[] {
            new ProfileSkillDto(3, "Communication", null),
            new ProfileSkillDto(2, "Teamwork", (ProficiencyLevel?)level)
        }, skills);
        Assert.Same(retained, _store.Profile.JobSeekerSkills.Single(skill => skill.SkillId == 2));
        Assert.All(_store.Profile.JobSeekerSkills, skill => Assert.Equal("jobseeker-1", skill.JobSeekerId));
        Assert.Equal(1, _store.SaveCalls);
        Assert.Equal("Existing introduction", _store.Profile.SelfIntroduction);
        Assert.Equal(new long[] { 1, 2 }, _store.Profile.JobSeekerPortfolioMedia.Select(media => media.Id));
        Assert.Equal(3, _store.AvailableSkills.Count);

        using var profileResponse = await _client.GetAsync(ProfilePath);
        profileResponse.EnsureSuccessStatusCode();
        var profile = await profileResponse.Content.ReadFromJsonAsync<ProfileWorkspaceDto>();
        Assert.Equal(skills, profile!.Skills);
        Assert.Equal(1, _store.SaveCalls);
    }

    [Fact]
    public async Task Skills_ShouldAcceptOmittedLevel_AndRepeatedEmptyReplacement()
    {
        SeedProfileSkills();
        using var first = await PutSkillsJsonAsync("{\"skills\":[{\"skillId\":2}]}");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Null(Assert.Single(_store.Profile.JobSeekerSkills).ProficiencyLevel);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var response = await PutSkillsJsonAsync("{\"skills\":[]}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("[]", await response.Content.ReadAsStringAsync());
            Assert.Empty(_store.Profile.JobSeekerSkills);
        }

        Assert.Equal(3, _store.SaveCalls);
        Assert.Equal(3, _store.AvailableSkills.Count);
    }

    [Theory]
    [InlineData("{\"skills\":null}", 2024)]
    [InlineData("{\"skills\":[null]}", 2025)]
    [InlineData("{\"skills\":[{\"skillId\":0}]}", 2025)]
    [InlineData("{\"skills\":[{\"skillId\":-1}]}", 2025)]
    [InlineData("{\"skills\":[{\"skillId\":2},{\"skillId\":2}]}", 2026)]
    [InlineData("{\"skills\":[{\"skillId\":2,\"proficiencyLevel\":-1}]}", 2027)]
    [InlineData("{\"skills\":[{\"skillId\":2,\"proficiencyLevel\":3}]}", 2027)]
    [InlineData("{\"skills\":[{\"skillId\":2,\"proficiencyLevel\":2},{\"skillId\":999}]}", 2028)]
    public async Task Skills_ShouldReturnBusinessErrorWithoutPartialChanges(string json, int code)
    {
        SeedProfileSkills();
        using var response = await PutSkillsJsonAsync(json);

        await AssertPortfolioErrorAsync(response, 400, code);
        Assert.Equal(new long[] { 1, 2 }, _store.Profile.JobSeekerSkills.Select(skill => skill.SkillId));
        Assert.All(_store.Profile.JobSeekerSkills, skill => Assert.Equal(ProficiencyLevel.Beginner, skill.ProficiencyLevel));
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(code == 2028 ? 1 : 0, _store.ReadCalls);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"skills\":[{}]}")]
    [InlineData("{\"skills\":[{\"skillId\":null}]}")]
    [InlineData("{\"skills\":[{\"skillId\":\"invalid\"}]}")]
    [InlineData("{\"skills\":[{\"skillId\":2,\"proficiencyLevel\":\"Advanced\"}]}")]
    [InlineData("{\"skills\":{}}")]
    [InlineData("{")]
    public async Task Skills_ShouldRejectMalformedOrIncompleteBodyBeforeHandler(string json)
    {
        SeedProfileSkills();
        using var response = await PutSkillsJsonAsync(json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(2, _store.Profile.JobSeekerSkills.Count);
    }

    [Theory]
    [InlineData(TestAnonymousHeader, "true", 401)]
    [InlineData(TestRoleHeader, "RECRUITER", 403)]
    [InlineData(TestRoleHeader, "MANAGER", 403)]
    public async Task Skills_ShouldAuthorizeBeforeMutation(string header, string value, int status)
    {
        SeedProfileSkills();
        using var request = new HttpRequestMessage(HttpMethod.Put, ProfilePath + "/skills")
        {
            Content = new StringContent("{\"skills\":[]}", Encoding.UTF8, "application/json")
        };
        request.Headers.Add(header, value);
        using var response = await _client.SendAsync(request);

        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(0, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(2, _store.Profile.JobSeekerSkills.Count);
    }

    [Theory]
    [InlineData("none", 401, 1001, 0)]
    [InlineData("jobseeker-missing", 404, 2001, 1)]
    public async Task Skills_ShouldRequireCurrentUsersProfile(string userId, int status, int code, int reads)
    {
        SeedProfileSkills();
        using var request = new HttpRequestMessage(HttpMethod.Put, ProfilePath + "/skills")
        {
            Content = new StringContent("{\"skills\":[]}", Encoding.UTF8, "application/json")
        };
        request.Headers.Add(TestUserIdHeader, userId);
        using var response = await _client.SendAsync(request);

        await AssertPortfolioErrorAsync(response, status, code);
        Assert.Equal(reads, _store.ReadCalls);
        Assert.Equal(0, _store.SaveCalls);
        Assert.Equal(2, _store.Profile.JobSeekerSkills.Count);
    }

    [Fact]
    public async Task Skills_ShouldReturn500WhenSaveFails()
    {
        SeedProfileSkills();
        _store.SaveException = new InvalidOperationException("Database unavailable");

        using var response = await PutSkillsJsonAsync("{\"skills\":[]}");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(1, _store.SaveCalls);
    }

    [Fact]
    public async Task Swagger_ShouldDescribeSkillsReplacementCommandAndRequiredFields()
    {
        using var response = await _client.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        var operation = root.GetProperty("paths").GetProperty(ProfilePath + "/skills").GetProperty("put");
        Assert.Equal("#/components/schemas/UpdateProfileSkillsCommand", operation.GetProperty("requestBody")
            .GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString());
        var schemas = root.GetProperty("components").GetProperty("schemas");
        Assert.Contains("skills", schemas.GetProperty("UpdateProfileSkillsCommand").GetProperty("required")
            .EnumerateArray().Select(property => property.GetString()));
        var itemSchema = schemas.GetProperty("UpdateProfileSkillItem");
        Assert.Contains("skillId", itemSchema.GetProperty("required").EnumerateArray().Select(property => property.GetString()));
        Assert.DoesNotContain("proficiencyLevel", itemSchema.GetProperty("required").EnumerateArray().Select(property => property.GetString()));
        Assert.Equal(new[] { 200, 400, 401, 403, 404 }, operation.GetProperty("responses")
            .EnumerateObject().Select(property => int.Parse(property.Name)).Order());
    }

    private Task<HttpResponseMessage> PutSkillsJsonAsync(string json) =>
        _client.PutAsync(ProfilePath + "/skills", new StringContent(json, Encoding.UTF8, "application/json"));

    private void SeedProfileSkills()
    {
        _store.Profile.User = new User { FullName = "Student" };
        _store.Profile.Location = new Point(105, 21) { SRID = 4326 };
        _store.AvailableSkills.AddRange([
            new Skill { Id = 1, Name = "Old skill" }, new Skill { Id = 2, Name = "Teamwork" },
            new Skill { Id = 3, Name = "Communication" }]);
        _store.Profile.SetSkill(_store.AvailableSkills[0], ProficiencyLevel.Beginner);
        _store.Profile.SetSkill(_store.AvailableSkills[1], ProficiencyLevel.Beginner);
    }
}
