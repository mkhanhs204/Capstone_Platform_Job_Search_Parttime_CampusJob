using System.Reflection;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileVisibility;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Infrastructure.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CampusJob.Integration.Tests;

public class ProfileVisibilityEndpointContractTests
{
    [Fact]
    public void Visibility_ShouldUseOwnerOnlyRouteAndDirectCommandBinding()
    {
        var method = typeof(JobSeekersController).GetMethod(nameof(JobSeekersController.UpdateMyProfileVisibility))!;

        Assert.Equal("me/profile/visibility", method.GetCustomAttribute<HttpPutAttribute>()?.Template);
        Assert.Equal("JobSeekerOnly", method.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        Assert.Equal(typeof(ProfileVisibilityDto), method.GetCustomAttributes<ProducesResponseTypeAttribute>()
            .Single(attribute => attribute.StatusCode == 200).Type);
        var parameters = method.GetParameters();
        Assert.Equal(2, parameters.Length);
        Assert.Equal(typeof(UpdateProfileVisibilityCommand), parameters[0].ParameterType);
        Assert.NotNull(parameters[0].GetCustomAttribute<FromBodyAttribute>());
        Assert.Equal(typeof(CancellationToken), parameters[1].ParameterType);
    }

    [Fact]
    public void ProductionServices_ShouldResolveScopedVisibilityHandlerAndSharedUtcClock()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:MyCnn"] = "Server=localhost;Port=3306;Database=campusjob;Uid=root;Pwd=test;"
        }).Build();
        services.AddLogging();
        services.AddCampusJobServices(configuration);
        using var provider = services.BuildServiceProvider();
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        var handler = first.ServiceProvider.GetRequiredService<UpdateProfileVisibilityHandler>();
        Assert.Same(handler, first.ServiceProvider.GetRequiredService<UpdateProfileVisibilityHandler>());
        Assert.NotSame(handler, second.ServiceProvider.GetRequiredService<UpdateProfileVisibilityHandler>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<UpdateProfileVisibilityValidator>());
        var clock = first.ServiceProvider.GetRequiredService<IClock>();
        Assert.IsType<SystemClock>(clock);
        Assert.Same(clock, second.ServiceProvider.GetRequiredService<IClock>());
        Assert.Equal(DateTimeKind.Utc, clock.UtcNow.Kind);
    }
}
