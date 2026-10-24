using System.Reflection;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateProfileSkills;
using CampusJob.Application.Features.JobSeekers.Queries.GetProfileSkillOptions;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CampusJob.Integration.Tests;

public class SkillOptionsEndpointContractTests
{
    [Fact]
    public void GetProfileSkillOptions_ShouldUseProtectedRouteAndDeclareListResponse()
    {
        var method = typeof(JobSeekersController).GetMethod(nameof(JobSeekersController.GetProfileSkillOptions));

        Assert.NotNull(method);
        Assert.Equal("me/profile/skills/options", method!.GetCustomAttribute<HttpGetAttribute>()?.Template);
        Assert.Equal("JobSeekerOnly", method.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        Assert.Equal(new[] { 200, 401, 403 }, method.GetCustomAttributes<ProducesResponseTypeAttribute>()
            .Select(attribute => attribute.StatusCode).Order());
        Assert.Equal(typeof(IReadOnlyList<SkillOptionDto>), method.GetCustomAttributes<ProducesResponseTypeAttribute>()
            .Single(attribute => attribute.StatusCode == 200).Type);
        Assert.Single(method.GetParameters());
        Assert.Equal(typeof(CancellationToken), method.GetParameters()[0].ParameterType);
    }

    [Fact]
    public void AddCampusJobServices_ShouldResolveScopedSkillOptionsDependencies()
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
        using var firstScope = provider.CreateScope();
        using var secondScope = provider.CreateScope();
        var firstRepository = firstScope.ServiceProvider.GetRequiredService<IJobSeekerSkillRepository>();

        Assert.IsType<JobSeekerSkillRepository>(firstRepository);
        Assert.Same(firstRepository, firstScope.ServiceProvider.GetRequiredService<IJobSeekerSkillRepository>());
        Assert.NotSame(firstRepository, secondScope.ServiceProvider.GetRequiredService<IJobSeekerSkillRepository>());
        Assert.NotNull(firstScope.ServiceProvider.GetRequiredService<GetProfileSkillOptionsHandler>());
        Assert.NotNull(firstScope.ServiceProvider.GetRequiredService<UpdateProfileSkillsHandler>());
        Assert.NotNull(firstScope.ServiceProvider.GetRequiredService<UpdateProfileSkillsValidator>());
    }
}
