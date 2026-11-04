using System.Reflection;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.AIModerationPolicies.Commands.CreateAIModerationPolicy;
using CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicy;
using CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicyStatus;
using CampusJob.Application.Features.AIModerationPolicies.Queries.GetAIModerationPolicies;
using CampusJob.Application.Features.AIModerationPolicies.Queries.GetAIModerationSummary;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CampusJob.Integration.Tests;

public class AIModerationPoliciesContractTests
{
    [Fact]
    public void Controller_ShouldHaveAuthorizeAttribute_WithAdminRole()
    {
        var authAttr = typeof(AIModerationPoliciesController).GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(authAttr);
        Assert.Equal("ADMIN", authAttr!.Roles);
    }

    [Fact]
    public void Controller_ShouldHaveCorrectRoute()
    {
        var routeAttr = typeof(AIModerationPoliciesController).GetCustomAttribute<RouteAttribute>();

        Assert.NotNull(routeAttr);
        Assert.Equal("api/admin/ai-moderation-policies", routeAttr!.Template);
    }

    [Fact]
    public void GetPolicies_ShouldHaveHttpGetAttribute()
    {
        var method = typeof(AIModerationPoliciesController).GetMethod(nameof(AIModerationPoliciesController.GetPolicies));

        Assert.NotNull(method);
        var httpGet = method!.GetCustomAttribute<HttpGetAttribute>();
        Assert.NotNull(httpGet);
    }

    [Fact]
    public void CreatePolicy_ShouldHaveHttpPostAttribute()
    {
        var method = typeof(AIModerationPoliciesController).GetMethod(nameof(AIModerationPoliciesController.CreatePolicy));

        Assert.NotNull(method);
        var httpPost = method!.GetCustomAttribute<HttpPostAttribute>();
        Assert.NotNull(httpPost);
    }

    [Fact]
    public void Summary_UsesTheAdminControllerAndSummaryRoute()
    {
        var route = typeof(AIModerationPoliciesController).GetMethod(nameof(AIModerationPoliciesController.GetSummary))!
            .GetCustomAttribute<HttpGetAttribute>();
        Assert.Equal("summary", route!.Template);
    }

    [Fact]
    public void UpdatePolicy_ShouldHaveHttpPutAttributeWithId()
    {
        var method = typeof(AIModerationPoliciesController).GetMethod(nameof(AIModerationPoliciesController.UpdatePolicy));

        Assert.NotNull(method);
        var httpPut = method!.GetCustomAttribute<HttpPutAttribute>();
        Assert.NotNull(httpPut);
        Assert.Equal("{id:long}", httpPut!.Template);
    }

    [Fact]
    public void UpdatePolicyStatus_ShouldHaveHttpPatchAttributeWithIdAndStatus()
    {
        var method = typeof(AIModerationPoliciesController).GetMethod(nameof(AIModerationPoliciesController.UpdatePolicyStatus));

        Assert.NotNull(method);
        var httpPatch = method!.GetCustomAttribute<HttpPatchAttribute>();
        Assert.NotNull(httpPatch);
        Assert.Equal("{id:long}/status", httpPatch!.Template);
    }

    [Fact]
    public void DependencyInjection_ShouldRegisterAIModerationPolicyDependencies()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:MyCnn"] = "Server=localhost;Port=3306;Database=campusjob;Uid=root;Pwd=test;"
            })
            .Build();

        services.AddLogging();
        services.AddCampusJobServices(configuration);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetService<IAIModerationPolicyRepository>());
        Assert.NotNull(scope.ServiceProvider.GetService<GetAIModerationPoliciesValidator>());
        Assert.NotNull(scope.ServiceProvider.GetService<GetAIModerationPoliciesHandler>());
        Assert.NotNull(scope.ServiceProvider.GetService<GetAIModerationSummaryHandler>());
        Assert.NotNull(scope.ServiceProvider.GetService<CreateAIModerationPolicyValidator>());
        Assert.NotNull(scope.ServiceProvider.GetService<CreateAIModerationPolicyHandler>());
        Assert.NotNull(scope.ServiceProvider.GetService<UpdateAIModerationPolicyValidator>());
        Assert.NotNull(scope.ServiceProvider.GetService<UpdateAIModerationPolicyHandler>());
        Assert.NotNull(scope.ServiceProvider.GetService<UpdateAIModerationPolicyStatusValidator>());
        Assert.NotNull(scope.ServiceProvider.GetService<UpdateAIModerationPolicyStatusHandler>());
    }
}
