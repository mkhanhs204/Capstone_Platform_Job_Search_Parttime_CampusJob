using System.Reflection;
using CampusJob.API.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.Integration.Tests;

public class JobSeekerProfileEndpointContractTests
{
    [Fact]
    public void GetMyProfile_ShouldUseSelfRouteAndJobSeekerPolicy()
    {
        var method = typeof(JobSeekersController).GetMethod(nameof(JobSeekersController.GetMyProfile));

        Assert.NotNull(method);
        var httpGet = method!.GetCustomAttribute<HttpGetAttribute>();
        var authorize = method.GetCustomAttribute<AuthorizeAttribute>();

        Assert.Equal("me/profile", httpGet?.Template);
        Assert.Equal("JobSeekerOnly", authorize?.Policy);
        Assert.Empty(method.GetParameters().Where(parameter =>
            parameter.ParameterType == typeof(string)));
    }
}
