using System.Reflection;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.JobSeekers.Commands.DeleteCv;
using CampusJob.Application.Features.JobSeekers.Commands.UploadCv;
using CampusJob.Application.Features.JobSeekers.Queries.GetCurrentCv;
using CampusJob.Application.Features.JobSeekers.Queries.GetCurrentCvAccess;
using CampusJob.Infrastructure.Integrations.Cloudinary;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CampusJob.Integration.Tests;

public class CurrentCvEndpointContractTests
{
    [Theory]
    [InlineData(nameof(JobSeekersController.GetCurrentCv), "me/profile/cv", typeof(CurrentCvDto))]
    [InlineData(nameof(JobSeekersController.GetCurrentCvAccess), "me/profile/cv/access", typeof(CvAccessDto))]
    public void CvActions_ShouldUseProtectedNoStoreRoutesAndApprovedDtos(string action, string route, Type responseType)
    {
        var method = typeof(JobSeekersController).GetMethod(action)!;
        Assert.Equal(route, method.GetCustomAttribute<HttpGetAttribute>()?.Template);
        Assert.Equal("JobSeekerOnly", method.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        Assert.Null(method.GetCustomAttribute<AllowAnonymousAttribute>());
        var cache = method.GetCustomAttribute<ResponseCacheAttribute>()!;
        Assert.True(cache.NoStore);
        Assert.Equal(ResponseCacheLocation.None, cache.Location);
        Assert.Equal(responseType, method.GetCustomAttributes<ProducesResponseTypeAttribute>().Single(attribute => attribute.StatusCode == 200).Type);
        Assert.DoesNotContain(method.GetParameters(), parameter => parameter.ParameterType == typeof(string));
    }

    [Fact]
    public void DeleteCvAction_ShouldUseProtectedNoStoreRouteAndNoContent()
    {
        var method = typeof(JobSeekersController).GetMethod(nameof(JobSeekersController.DeleteMyCv))!;
        Assert.Equal("me/profile/cv", method.GetCustomAttribute<HttpDeleteAttribute>()?.Template);
        Assert.Equal("JobSeekerOnly", method.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        Assert.Null(method.GetCustomAttribute<AllowAnonymousAttribute>());
        var cache = method.GetCustomAttribute<ResponseCacheAttribute>()!;
        Assert.True(cache.NoStore);
        Assert.Equal(ResponseCacheLocation.None, cache.Location);
        Assert.Contains(method.GetCustomAttributes<ProducesResponseTypeAttribute>(), attribute => attribute.StatusCode == 204);
        Assert.DoesNotContain(method.GetParameters(), parameter => parameter.ParameterType == typeof(string));
    }

    [Fact]
    public void CvDtos_ShouldNotContainOwnerStorageReferenceOrCredentials()
    {
        Assert.Equal(new[] { "Id", "OriginalFileName", "UploadedAtUtc" }, typeof(CurrentCvDto).GetProperties().Select(property => property.Name).Order());
        Assert.Equal(new[] { "AccessUrl", "ExpiresAtUtc" }, typeof(CvAccessDto).GetProperties().Select(property => property.Name).Order());
        var download = typeof(JobSeekersController).GetMethod(nameof(JobSeekersController.GetCurrentCvAccess))!.GetParameters()
            .Single(parameter => parameter.Name == "download");
        Assert.Equal(typeof(bool), download.ParameterType);
        Assert.Equal(false, download.DefaultValue);
        Assert.NotNull(download.GetCustomAttribute<FromQueryAttribute>());
    }

    [Fact]
    public void ProductionDi_ShouldResolveScopedCvDependenciesWithoutCloudCredentialsOrNetwork()
    {
        var services = Services(new Dictionary<string, string?>());
        using var provider = services.BuildServiceProvider();
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();
        var repository = first.ServiceProvider.GetRequiredService<IJobSeekerCvRepository>();
        Assert.IsType<JobSeekerCvRepository>(repository);
        Assert.Same(repository, first.ServiceProvider.GetRequiredService<IJobSeekerCvRepository>());
        Assert.NotSame(repository, second.ServiceProvider.GetRequiredService<IJobSeekerCvRepository>());
        var storage = first.ServiceProvider.GetRequiredService<IProtectedDocumentStorage>();
        Assert.IsType<CloudinaryProtectedDocumentStorage>(storage);
        Assert.NotSame(storage, second.ServiceProvider.GetRequiredService<IProtectedDocumentStorage>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<GetCurrentCvHandler>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<GetCurrentCvAccessHandler>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<UploadCvHandler>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<DeleteCvHandler>());
        // Existing portfolio storage registration stays unchanged.
        Assert.IsType<CloudinaryFileStorage>(first.ServiceProvider.GetRequiredService<IFileStorage>());
    }

    [Fact]
    public async Task ProductionStorage_ShouldFailClosedOnMissingConfiguration()
    {
        using var provider = Services(new Dictionary<string, string?>()).BuildServiceProvider();
        using var scope = provider.CreateScope();
        var storage = scope.ServiceProvider.GetRequiredService<IProtectedDocumentStorage>();
        var error = await Assert.ThrowsAsync<AppException>(() => storage.CreateReadAccessAsync("legacy-public-url", "owner", false));
        Assert.Same(ErrorCode.ProtectedDocumentStorageNotConfigured, error.ErrorCode);
    }

    [Fact]
    public void ProductionOptions_ShouldBindExplicitCvSettingsFromConfiguration()
    {
        var services = Services(new Dictionary<string, string?>
        {
            ["Cloudinary:CloudName"] = "test-cloud", ["Cloudinary:ApiKey"] = "test-key",
            ["Cloudinary:ApiSecret"] = "dummy-test-secret", ["Cloudinary:CvAccessLifetimeSeconds"] = "600"
        });
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<CloudinaryCvStorageOptions>>().Value;
        Assert.Equal("test-cloud", options.CloudName);
        Assert.Equal("test-key", options.ApiKey);
        Assert.Equal("dummy-test-secret", options.ApiSecret);
        Assert.Equal(600, options.CvAccessLifetimeSeconds);
    }

    private static ServiceCollection Services(Dictionary<string, string?> settings)
    {
        settings["ConnectionStrings:MyCnn"] = "Server=localhost;Database=unused;Uid=root;Pwd=test;";
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCampusJobServices(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        return services;
    }
}
