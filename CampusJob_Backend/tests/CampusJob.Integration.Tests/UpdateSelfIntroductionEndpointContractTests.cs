using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using CampusJob.API.Contracts.JobSeekers;
using CampusJob.API.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.Integration.Tests;

public class UpdateSelfIntroductionEndpointContractTests
{
    [Fact]
    public void UpdateMySelfIntroduction_ShouldUseSelfRouteAndJobSeekerPolicy()
    {
        var method = typeof(JobSeekersController)
            .GetMethod(nameof(JobSeekersController.UpdateMySelfIntroduction));

        Assert.NotNull(method);
        Assert.Equal(
            "me/profile/self-introduction",
            method!.GetCustomAttribute<HttpPutAttribute>()?.Template);
        Assert.Equal(
            "JobSeekerOnly",
            method.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        Assert.DoesNotContain(
            method.GetParameters(),
            parameter => parameter.ParameterType == typeof(string));
    }

    [Fact]
    public void UpdateMySelfIntroduction_ShouldDeclareExpectedResponseStatuses()
    {
        var method = typeof(JobSeekersController)
            .GetMethod(nameof(JobSeekersController.UpdateMySelfIntroduction));

        Assert.NotNull(method);
        var statuses = method!
            .GetCustomAttributes<ProducesResponseTypeAttribute>()
            .Select(attribute => attribute.StatusCode)
            .ToHashSet();

        Assert.Contains(StatusCodes.Status200OK, statuses);
        Assert.Contains(StatusCodes.Status400BadRequest, statuses);
        Assert.Contains(StatusCodes.Status401Unauthorized, statuses);
        Assert.Contains(StatusCodes.Status403Forbidden, statuses);
        Assert.Contains(StatusCodes.Status404NotFound, statuses);
    }

    [Fact]
    public void Request_ShouldRejectMissingProperty_ButAllowExplicitNull()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<UpdateSelfIntroductionRequest>("{}", options));

        var request = JsonSerializer.Deserialize<UpdateSelfIntroductionRequest>(
            "{\"selfIntroduction\":null}",
            options);

        Assert.NotNull(request);
        Assert.Null(request.SelfIntroduction);
        Assert.NotNull(typeof(UpdateSelfIntroductionRequest)
            .GetProperty(nameof(UpdateSelfIntroductionRequest.SelfIntroduction))?
            .GetCustomAttribute<JsonRequiredAttribute>());
    }
}
