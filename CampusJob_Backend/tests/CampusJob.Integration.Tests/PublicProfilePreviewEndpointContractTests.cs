using System.Reflection;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyPublicProfilePreview;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CampusJob.Integration.Tests;

public class PublicProfilePreviewEndpointContractTests
{
    [Fact]
    public void Preview_ShouldUseOwnerOnlyRouteAndDeclareReadResponse()
    {
        var method = typeof(JobSeekersController).GetMethod(nameof(JobSeekersController.GetMyPublicProfilePreview))!;

        Assert.Equal("me/profile/preview", method.GetCustomAttribute<HttpGetAttribute>()?.Template);
        Assert.Equal("JobSeekerOnly", method.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        Assert.Null(method.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Equal(new[] { 200, 401, 403, 404 }, method.GetCustomAttributes<ProducesResponseTypeAttribute>()
            .Select(attribute => attribute.StatusCode).Order());
        Assert.Equal(typeof(PublicProfilePreviewDto), method.GetCustomAttributes<ProducesResponseTypeAttribute>()
            .Single(attribute => attribute.StatusCode == 200).Type);
        Assert.Equal(typeof(CancellationToken), Assert.Single(method.GetParameters()).ParameterType);
    }

    [Fact]
    public void PreviewDto_ShouldExposeOnlyApprovedFieldsIncludingNestedContracts()
    {
        Assert.Equal(new[] { "AvatarUrl", "DisplayName", "PortfolioMedia", "SelfIntroduction", "Skills", "WorkExperiences" },
            typeof(PublicProfilePreviewDto).GetProperties().Select(property => property.Name).Order());
        Assert.Equal(new[] { "Name", "ProficiencyLevel", "SkillId" },
            typeof(ProfileSkillDto).GetProperties().Select(property => property.Name).Order());
        Assert.Equal(new[] { "Caption", "DisplayOrder", "Id", "MediaType", "MediaUrl" },
            typeof(PortfolioMediaDto).GetProperties().Select(property => property.Name).Order());
        Assert.Equal(new[] { "Description", "EmploymentType", "EndDate", "Evidence", "Id", "IsCurrent", "Organization", "RecurringShift", "Role", "StartDate" },
            typeof(ProfileWorkExperienceDto).GetProperties().Select(property => property.Name).Order());
    }

    [Fact]
    public void ProductionServices_ShouldResolveScopedPreviewHandler()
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

        var handler = first.ServiceProvider.GetRequiredService<GetMyPublicProfilePreviewHandler>();
        Assert.Same(handler, first.ServiceProvider.GetRequiredService<GetMyPublicProfilePreviewHandler>());
        Assert.NotSame(handler, second.ServiceProvider.GetRequiredService<GetMyPublicProfilePreviewHandler>());
    }
}
