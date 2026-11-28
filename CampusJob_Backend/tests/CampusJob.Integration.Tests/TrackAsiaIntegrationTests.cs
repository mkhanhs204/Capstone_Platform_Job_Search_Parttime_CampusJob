using System.Net;
using System.Text;
using CampusJob.API.Controllers;
using CampusJob.API.Extensions;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.Locations.Commands.ConvertAddress;
using CampusJob.Application.Features.Locations.Commands.GeocodeAddress;
using CampusJob.Application.Features.Locations.Commands.ReverseGeocode;
using CampusJob.Application.Features.Locations.DTOs;
using CampusJob.Infrastructure.Integrations.TrackAsia;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CampusJob.Integration.Tests;

public class TrackAsiaIntegrationTests
{
    [Fact]
    public async Task GeocodeAddressDetailedAsync_ShouldSendNewAdminAndIncludeOldAdminQueryParams_AndParseBothBoundaries()
    {
        Uri? capturedUri = null;
        var handler = new StubHttpMessageHandler(req =>
        {
            capturedUri = req.RequestUri;
            const string json = """
            {
              "status": "OK",
              "results": [
                {
                  "formatted_address": "86 Đường Cao Thắng, Phường Bàn Cờ, Thành phố Hồ Chí Minh",
                  "old_formatted_address": "86 Đường Cao Thắng, Phường 4, Quận 3, Thành phố Hồ Chí Minh",
                  "geometry": {
                    "location": {
                      "lat": 10.77099,
                      "lng": 106.68111
                    }
                  }
                }
              ]
            }
            """;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });

        var config = BuildConfig(new Dictionary<string, string?>
        {
            ["TrackAsia:BaseUrl"] = "https://maps.track-asia.com",
            ["TrackAsia:ApiKey"] = "test-trackasia-key",
            ["TrackAsia:NewAdmin"] = "true",
            ["TrackAsia:IncludeOldAdmin"] = "true"
        });

        var service = new TrackAsiaLocationService(new HttpClient(handler), config, NullLogger<TrackAsiaLocationService>.Instance);

        var result = await service.GeocodeAddressDetailedAsync("86 Cao Thắng, Quận 3, TP.HCM");

        Assert.NotNull(result);
        Assert.NotNull(capturedUri);
        Assert.Equal("/api/v2/geocode/json", capturedUri!.AbsolutePath);

        var query = QueryHelpers.ParseQuery(capturedUri.Query);
        Assert.Equal("86 Cao Thắng, Quận 3, TP.HCM", query["address"].ToString());
        Assert.Equal("test-trackasia-key", query["key"].ToString());
        Assert.Equal("true", query["new_admin"].ToString());
        Assert.Equal("true", query["include_old_admin"].ToString());
        Assert.Equal("1", query["size"].ToString());

        Assert.Equal(10.77099, result!.Latitude);
        Assert.Equal(106.68111, result.Longitude);
        Assert.Equal("86 Đường Cao Thắng, Phường Bàn Cờ, Thành phố Hồ Chí Minh", result.FormattedAddress);
        Assert.Equal("86 Đường Cao Thắng, Phường 4, Quận 3, Thành phố Hồ Chí Minh", result.OldFormattedAddress);
    }

    [Fact]
    public async Task ConvertAdminAddressAsync_ShouldCallPlaceConvertEndpoint_WithMigrateTypeAndLatLng()
    {
        Uri? capturedUri = null;
        var handler = new StubHttpMessageHandler(req =>
        {
            capturedUri = req.RequestUri;
            const string json = """
            {
              "status": "OK",
              "results": [
                {
                  "formatted_address": "Phường Bàn Cờ, Thành phố Hồ Chí Minh",
                  "migrate_type": "old_to_new"
                }
              ]
            }
            """;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });

        var config = BuildConfig(new Dictionary<string, string?>
        {
            ["TrackAsia:BaseUrl"] = "https://maps.track-asia.com",
            ["TrackAsia:ApiKey"] = "test-trackasia-key"
        });

        var service = new TrackAsiaLocationService(new HttpClient(handler), config, NullLogger<TrackAsiaLocationService>.Instance);

        var result = await service.ConvertAdminAddressAsync(
            "Phường 4, Quận 3, Thành phố Hồ Chí Minh",
            "old_to_new",
            10.77099,
            106.68111);

        Assert.NotNull(result);
        Assert.NotNull(capturedUri);
        Assert.Equal("/api/v2/place/convert/json", capturedUri!.AbsolutePath);

        var query = QueryHelpers.ParseQuery(capturedUri.Query);
        Assert.Equal("Phường 4, Quận 3, Thành phố Hồ Chí Minh", query["text"].ToString());
        Assert.Equal("old_to_new", query["migrate_type"].ToString());
        Assert.Equal("10.77099,106.68111", query["latlng"].ToString());
        Assert.Equal("test-trackasia-key", query["key"].ToString());

        Assert.Equal("Phường Bàn Cờ, Thành phố Hồ Chí Minh", result!.ConvertedAddress);
        Assert.Equal("old_to_new", result.MigrateType);
    }

    [Fact]
    public async Task GeocodeAddressDetailedAsync_ShouldReturnNull_WhenTrackAsiaReturnsZeroResults()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"status":"ZERO_RESULTS","results":[]}""", Encoding.UTF8, "application/json")
        });

        var config = BuildConfig(new Dictionary<string, string?>
        {
            ["TrackAsia:ApiKey"] = "test-trackasia-key"
        });

        var service = new TrackAsiaLocationService(new HttpClient(handler), config, NullLogger<TrackAsiaLocationService>.Instance);

        var result = await service.GeocodeAddressDetailedAsync("Địa chỉ không tồn tại");

        Assert.Null(result);
    }

    [Fact]
    public async Task LocationsController_ShouldIntegrateWithTrackAsiaService_EndToEnd()
    {
        var handler = new StubHttpMessageHandler(req =>
        {
            var json = req.RequestUri!.AbsolutePath.Contains("/geocode/")
                ? """
                  {
                    "status": "OK",
                    "results": [
                      {
                        "formatted_address": "227 Đường Nguyễn Văn Cừ, Phường Chợ Quán, Thành phố Hồ Chí Minh",
                        "old_formatted_address": "227 Đường Nguyễn Văn Cừ, Phường 4, Quận 5, Thành phố Hồ Chí Minh",
                        "geometry": { "location": { "lat": 10.7628, "lng": 106.6825 } }
                      }
                    ]
                  }
                  """
                : """
                  {
                    "status": "OK",
                    "results": [
                      {
                        "formatted_address": "Phường Chợ Quán, Thành phố Hồ Chí Minh",
                        "migrate_type": "old_to_new"
                      }
                    ]
                  }
                  """;

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });

        var config = BuildConfig(new Dictionary<string, string?>
        {
            ["TrackAsia:ApiKey"] = "test-trackasia-key"
        });

        var service = new TrackAsiaLocationService(new HttpClient(handler), config, NullLogger<TrackAsiaLocationService>.Instance);
        var controller = new LocationsController(
            new GeocodeAddressHandler(service),
            new ConvertAddressHandler(service));

        var geocodeAction = await controller.GeocodeAddress(
            new GeocodeAddressCommand("227 Nguyễn Văn Cừ, Quận 5, TP.HCM"),
            CancellationToken.None);
        var geocodeOk = Assert.IsType<OkObjectResult>(geocodeAction.Result);
        var geocodeDto = Assert.IsType<GeocodeResultDto>(geocodeOk.Value);
        Assert.Equal(10.7628, geocodeDto.Latitude);
        Assert.Equal("227 Đường Nguyễn Văn Cừ, Phường Chợ Quán, Thành phố Hồ Chí Minh", geocodeDto.FormattedAddress);
        Assert.Equal("227 Đường Nguyễn Văn Cừ, Phường 4, Quận 5, Thành phố Hồ Chí Minh", geocodeDto.OldFormattedAddress);

        var convertAction = await controller.ConvertAdminAddress(
            new ConvertAddressCommand("Phường 4, Quận 5, TP.HCM", "old_to_new"),
            CancellationToken.None);
        var convertOk = Assert.IsType<OkObjectResult>(convertAction.Result);
        var convertDto = Assert.IsType<ConvertAddressResultDto>(convertOk.Value);
        Assert.Equal("Phường Chợ Quán, Thành phố Hồ Chí Minh", convertDto.ConvertedAddress);
    }

    [Fact]
    public void DependencyInjection_ShouldResolveTrackAsiaLocationServiceAndHandlers()
    {
        var services = new ServiceCollection();
        var config = BuildConfig(new Dictionary<string, string?>
        {
            ["ConnectionStrings:MyCnn"] = "Server=localhost;Port=3306;Database=campusjob;Uid=root;Pwd=test;",
            ["TrackAsia:ApiKey"] = "test-trackasia-key"
        });

        services.AddLogging();
        services.AddCampusJobServices(config);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var locationService = scope.ServiceProvider.GetService<ILocationService>();
        Assert.IsType<TrackAsiaLocationService>(locationService);
        Assert.NotNull(scope.ServiceProvider.GetService<GeocodeAddressHandler>());
        Assert.NotNull(scope.ServiceProvider.GetService<ConvertAddressHandler>());
        Assert.NotNull(scope.ServiceProvider.GetService<ReverseGeocodeHandler>());
    }

    [Fact]
    public async Task ReverseGeocodeAsync_ShouldSendLatLngAndAdminParams_AndReturnIsFallbackFalse()
    {
        Uri? capturedUri = null;
        var handler = new StubHttpMessageHandler(req =>
        {
            capturedUri = req.RequestUri;
            const string json = """
            {
              "status": "OK",
              "results": [
                {
                  "formatted_address": "Xã Hoà Lạc, Thành phố Hà Nội",
                  "old_formatted_address": "Xã Thạch Hòa, Huyện Thạch Thất, Thành phố Hà Nội"
                }
              ]
            }
            """;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });

        var config = BuildConfig(new Dictionary<string, string?>
        {
            ["TrackAsia:BaseUrl"] = "https://maps.track-asia.com",
            ["TrackAsia:ApiKey"] = "test-trackasia-key",
            ["TrackAsia:NewAdmin"] = "true",
            ["TrackAsia:IncludeOldAdmin"] = "true"
        });

        var service = new TrackAsiaLocationService(new HttpClient(handler), config, NullLogger<TrackAsiaLocationService>.Instance);

        var result = await service.ReverseGeocodeAsync(21.0134, 105.5253);

        Assert.NotNull(result);
        Assert.NotNull(capturedUri);
        Assert.Equal("/api/v2/geocode/json", capturedUri!.AbsolutePath);

        var query = QueryHelpers.ParseQuery(capturedUri.Query);
        Assert.Equal("21.0134,105.5253", query["latlng"].ToString());
        Assert.Equal("true", query["new_admin"].ToString());
        Assert.Equal("true", query["include_old_admin"].ToString());
        Assert.Equal("1", query["size"].ToString());

        Assert.Equal("Xã Hoà Lạc, Thành phố Hà Nội", result!.FormattedAddress);
        Assert.Equal("Xã Thạch Hòa, Huyện Thạch Thất, Thành phố Hà Nội", result.OldFormattedAddress);
        Assert.False(result.IsFallback);
    }

    [Fact]
    public async Task ReverseGeocodeAsync_ShouldReturnFallbackWithIsFallbackTrue_WhenApiKeyMissing()
    {
        var handler = new StubHttpMessageHandler(_ => throw new InvalidOperationException("Should not call network without API key"));
        var config = BuildConfig(new Dictionary<string, string?>
        {
            ["TrackAsia:ApiKey"] = ""
        });

        var service = new TrackAsiaLocationService(new HttpClient(handler), config, NullLogger<TrackAsiaLocationService>.Instance);

        var result = await service.ReverseGeocodeAsync(21.0134, 105.5253);

        Assert.NotNull(result);
        Assert.True(result!.IsFallback);
        Assert.Equal(21.0134, result.Latitude);
        Assert.Equal(105.5253, result.Longitude);
    }

    private static IConfiguration BuildConfig(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
