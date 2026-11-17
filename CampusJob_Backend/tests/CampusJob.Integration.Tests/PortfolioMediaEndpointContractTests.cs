using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using CampusJob.API.Contracts.JobSeekers;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.DeletePortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.UploadPortfolioMedia;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CampusJob.Integration.Tests;

public class PortfolioMediaEndpointContractTests
{
    [Theory]
    [MemberData(nameof(EndpointContracts))]
    public void Endpoint_ShouldUseExpectedRouteVerbPolicyAndStatuses(
        string methodName,
        Type httpAttributeType,
        string route,
        int[] expectedStatuses)
    {
        var method = typeof(JobSeekersController).GetMethod(methodName);

        Assert.NotNull(method);
        var httpAttribute = Assert.Single(method!.GetCustomAttributes()
            .OfType<HttpMethodAttribute>()
            .Where(attribute => attribute.GetType() == httpAttributeType));
        Assert.Equal(route, httpAttribute.Template);
        Assert.Equal("JobSeekerOnly", method.GetCustomAttribute<AuthorizeAttribute>()?.Policy);

        var statuses = method.GetCustomAttributes<ProducesResponseTypeAttribute>()
            .Select(attribute => attribute.StatusCode)
            .ToHashSet();
        Assert.Equal(expectedStatuses.Order(), statuses.Order());
    }

    public static IEnumerable<object[]> EndpointContracts()
    {
        yield return
        [
            nameof(JobSeekersController.UploadPortfolioMedia),
            typeof(HttpPostAttribute),
            "me/profile/portfolio-media/files",
            new[] { 201, 400, 401, 403, 404, 409 }
        ];
        yield return
        [
            nameof(JobSeekersController.AddPortfolioLink),
            typeof(HttpPostAttribute),
            "me/profile/portfolio-media/links",
            new[] { 201, 400, 401, 403, 404, 409 }
        ];
        yield return
        [
            nameof(JobSeekersController.ReorderPortfolioMedia),
            typeof(HttpPutAttribute),
            "me/profile/portfolio-media/order",
            new[] { 200, 400, 401, 403, 404 }
        ];
        yield return
        [
            nameof(JobSeekersController.DeletePortfolioMedia),
            typeof(HttpDeleteAttribute),
            "me/profile/portfolio-media/{mediaId:long}",
            new[] { 204, 400, 401, 403, 404 }
        ];
    }

    [Fact]
    public void UploadEndpoint_ShouldConsumeMultipartFormDataAndRequireFileAndMediaType()
    {
        var method = typeof(JobSeekersController)
            .GetMethod(nameof(JobSeekersController.UploadPortfolioMedia));

        Assert.NotNull(method);
        var consumes = method!.GetCustomAttribute<ConsumesAttribute>();
        Assert.NotNull(consumes);
        Assert.Contains("multipart/form-data", consumes!.ContentTypes);

        var requestParameter = Assert.Single(method.GetParameters(),
            parameter => parameter.ParameterType == typeof(UploadPortfolioMediaRequest));
        Assert.NotNull(requestParameter.GetCustomAttribute<FromFormAttribute>());
        Assert.NotNull(typeof(UploadPortfolioMediaRequest)
            .GetProperty(nameof(UploadPortfolioMediaRequest.File))?
            .GetCustomAttribute<RequiredAttribute>());
        Assert.NotNull(typeof(UploadPortfolioMediaRequest)
            .GetProperty(nameof(UploadPortfolioMediaRequest.MediaType))?
            .GetCustomAttribute<RequiredAttribute>());

        var keyParameter = method.GetParameters().SingleOrDefault(p => p.Name == "idempotencyKey");
        Assert.NotNull(keyParameter);
        Assert.Equal("Idempotency-Key", keyParameter!.GetCustomAttribute<FromHeaderAttribute>()?.Name);
        Assert.True(keyParameter.HasDefaultValue);
    }

    [Theory]
    [InlineData(nameof(JobSeekersController.AddPortfolioLink), typeof(AddPortfolioLinkCommand))]
    [InlineData(nameof(JobSeekersController.ReorderPortfolioMedia), typeof(ReorderPortfolioMediaCommand))]
    public void JsonEndpoint_ShouldAcceptCommandFromBody(string methodName, Type commandType)
    {
        var method = typeof(JobSeekersController).GetMethod(methodName);

        Assert.NotNull(method);
        var commandParameter = Assert.Single(method!.GetParameters(),
            parameter => parameter.ParameterType == commandType);
        Assert.NotNull(commandParameter.GetCustomAttribute<FromBodyAttribute>());
        if (methodName == nameof(JobSeekersController.AddPortfolioLink))
        {
            var keyParameter = method.GetParameters().SingleOrDefault(p => p.Name == "idempotencyKey");
            Assert.NotNull(keyParameter);
            Assert.Equal("Idempotency-Key", keyParameter!.GetCustomAttribute<FromHeaderAttribute>()?.Name);
            Assert.True(keyParameter.HasDefaultValue);
        }
    }

    [Fact]
    public void LinkCommand_ShouldRejectMissingUrl()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<AddPortfolioLinkCommand>("{}", options));

        var command = JsonSerializer.Deserialize<AddPortfolioLinkCommand>(
            "{\"url\":\"https://example.com\"}", options);
        Assert.Equal("https://example.com", command?.Url);
        Assert.Null(command?.Caption);
        Assert.NotNull(typeof(AddPortfolioLinkCommand)
            .GetProperty(nameof(AddPortfolioLinkCommand.Url))?
            .GetCustomAttribute<JsonRequiredAttribute>());
    }

    [Fact]
    public void ReorderCommand_ShouldRejectMissingOrderedMediaIds()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<ReorderPortfolioMediaCommand>("{}", options));

        var command = JsonSerializer.Deserialize<ReorderPortfolioMediaCommand>(
            "{\"orderedMediaIds\":[3,1,2]}", options);
        Assert.Equal(new long[] { 3, 1, 2 }, command?.OrderedMediaIds);
        Assert.NotNull(typeof(ReorderPortfolioMediaCommand)
            .GetProperty(nameof(ReorderPortfolioMediaCommand.OrderedMediaIds))?
            .GetCustomAttribute<JsonRequiredAttribute>());
    }

    [Fact]
    public void AddCampusJobServices_ShouldRegisterPortfolioMediaDependencies()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:MyCnn"] =
                    "Server=localhost;Port=3306;Database=campusjob;Uid=root;Pwd=test;"
            })
            .Build();

        services.AddLogging();
        services.AddCampusJobServices(configuration);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var scopedProvider = scope.ServiceProvider;

        Assert.IsType<JobSeekerPortfolioMediaRepository>(
            scopedProvider.GetRequiredService<IJobSeekerPortfolioMediaRepository>());
        Assert.NotNull(scopedProvider.GetService<UploadPortfolioMediaValidator>());
        Assert.NotNull(scopedProvider.GetService<UploadPortfolioMediaHandler>());
        Assert.NotNull(scopedProvider.GetService<AddPortfolioLinkValidator>());
        Assert.NotNull(scopedProvider.GetService<AddPortfolioLinkHandler>());
        Assert.NotNull(scopedProvider.GetService<ReorderPortfolioMediaValidator>());
        Assert.NotNull(scopedProvider.GetService<ReorderPortfolioMediaHandler>());
        Assert.NotNull(scopedProvider.GetService<DeletePortfolioMediaValidator>());
        Assert.NotNull(scopedProvider.GetService<DeletePortfolioMediaHandler>());
    }
}
