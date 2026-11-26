using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Locations.Commands.ConvertAddress;
using CampusJob.Application.Features.Locations.Commands.GeocodeAddress;
using CampusJob.Application.Features.Locations.Commands.ReverseGeocode;
using CampusJob.Application.Features.Locations.DTOs;
using Xunit;

namespace CampusJob.Application.Tests;

public class TrackAsiaLocationTests
{
    [Fact]
    public async Task GeocodeAddressHandler_ReturnsNewAndOldFormattedAddresses_WhenTrackAsiaResolvesAddress()
    {
        // Arrange
        var locationService = new StubTrackAsiaLocationService();
        var handler = new GeocodeAddressHandler(locationService);
        var command = new GeocodeAddressCommand("  86 Cao Thắng, Phường 4, Quận 3, TP.HCM  ");

        // Act
        var result = await handler.HandleAsync(command, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal("86 Cao Thắng, Phường 4, Quận 3, TP.HCM", result.Value!.InputAddress);
        Assert.Equal(10.77099, result.Value.Latitude);
        Assert.Equal(106.68111, result.Value.Longitude);
        Assert.Equal("86 Đường Cao Thắng, Phường Bàn Cờ, Thành phố Hồ Chí Minh", result.Value.FormattedAddress);
        Assert.Equal("86 Đường Cao Thắng, Phường 4, Quận 3, Thành phố Hồ Chí Minh", result.Value.OldFormattedAddress);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GeocodeAddressHandler_ThrowsAddressRequired_WhenAddressIsBlank(string blankAddress)
    {
        var handler = new GeocodeAddressHandler(new StubTrackAsiaLocationService());

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GeocodeAddressCommand(blankAddress), CancellationToken.None));

        Assert.Equal(ErrorCode.AddressRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task GeocodeAddressHandler_ThrowsGeocodingFailed_WhenServiceReturnsNull()
    {
        var locationService = new StubTrackAsiaLocationService { ShouldFail = true };
        var handler = new GeocodeAddressHandler(locationService);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GeocodeAddressCommand("Địa chỉ không tồn tại"), CancellationToken.None));

        Assert.Equal(ErrorCode.GeocodingFailed.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task ConvertAddressHandler_ConvertsOldAdminToNew34ProvinceBoundary_WhenOldToNewRequested()
    {
        var locationService = new StubTrackAsiaLocationService();
        var handler = new ConvertAddressHandler(locationService);

        var result = await handler.HandleAsync(
            new ConvertAddressCommand("Phường 4, Quận 3, Thành phố Hồ Chí Minh", "old_to_new"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal("Phường Bàn Cờ, Thành phố Hồ Chí Minh", result.Value!.ConvertedAddress);
        Assert.Equal("old_to_new", result.Value.MigrateType);
    }

    [Fact]
    public async Task ConvertAddressHandler_ConvertsNewAdminToOld64ProvinceBoundary_WhenNewToOldRequested()
    {
        var locationService = new StubTrackAsiaLocationService();
        var handler = new ConvertAddressHandler(locationService);

        var result = await handler.HandleAsync(
            new ConvertAddressCommand("Phường Bàn Cờ, Thành phố Hồ Chí Minh", "new_to_old"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal("Phường 4, Quận 3, Thành phố Hồ Chí Minh", result.Value!.ConvertedAddress);
        Assert.Equal("new_to_old", result.Value.MigrateType);
    }

    [Fact]
    public async Task ConvertAddressHandler_ThrowsAddressRequired_WhenAddressIsBlank()
    {
        var handler = new ConvertAddressHandler(new StubTrackAsiaLocationService());

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ConvertAddressCommand("   ", "old_to_new"), CancellationToken.None));

        Assert.Equal(ErrorCode.AddressRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task ReverseGeocodeHandler_ReturnsFormattedAddress_WhenCoordinatesAreValid()
    {
        var handler = new ReverseGeocodeHandler(new StubTrackAsiaLocationService());

        var result = await handler.HandleAsync(new ReverseGeocodeCommand(10.77099, 106.68111), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal(10.77099, result.Value!.Latitude);
        Assert.Equal(106.68111, result.Value.Longitude);
        Assert.Equal("86 Đường Cao Thắng, Phường Bàn Cờ, Thành phố Hồ Chí Minh", result.Value.FormattedAddress);
    }

    [Theory]
    [InlineData(-91, 106.68)]
    [InlineData(91, 106.68)]
    [InlineData(10.77, -181)]
    [InlineData(10.77, 181)]
    public async Task ReverseGeocodeHandler_ThrowsValidationException_WhenCoordinatesOutOfRange(double lat, double lng)
    {
        var handler = new ReverseGeocodeHandler(new StubTrackAsiaLocationService());

        await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(new ReverseGeocodeCommand(lat, lng), CancellationToken.None));
    }

    [Fact]
    public async Task ReverseGeocodeHandler_ThrowsGeocodingFailed_WhenServiceReturnsNull()
    {
        var handler = new ReverseGeocodeHandler(new StubTrackAsiaLocationService { ShouldFail = true });

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new ReverseGeocodeCommand(10.77099, 106.68111), CancellationToken.None));

        Assert.Equal(ErrorCode.GeocodingFailed.Code, ex.ErrorCode.Code);
    }

    private sealed class StubTrackAsiaLocationService : ILocationService
    {
        public bool ShouldFail { get; set; }

        public Task<(double Latitude, double Longitude)?> GeocodeAddressAsync(
            string address,
            CancellationToken cancellationToken = default)
        {
            if (ShouldFail)
                return Task.FromResult<(double, double)?>(null);

            return Task.FromResult<(double, double)?>((10.77099, 106.68111));
        }

        public Task<GeocodeResultDto?> GeocodeAddressDetailedAsync(
            string address,
            CancellationToken cancellationToken = default)
        {
            if (ShouldFail)
                return Task.FromResult<GeocodeResultDto?>(null);

            return Task.FromResult<GeocodeResultDto?>(new GeocodeResultDto(
                Latitude: 10.77099,
                Longitude: 106.68111,
                InputAddress: address,
                FormattedAddress: "86 Đường Cao Thắng, Phường Bàn Cờ, Thành phố Hồ Chí Minh",
                OldFormattedAddress: "86 Đường Cao Thắng, Phường 4, Quận 3, Thành phố Hồ Chí Minh"));
        }

        public Task<ConvertAddressResultDto?> ConvertAdminAddressAsync(
            string address,
            string migrateType = "old_to_new",
            double? latitude = null,
            double? longitude = null,
            CancellationToken cancellationToken = default)
        {
            if (ShouldFail)
                return Task.FromResult<ConvertAddressResultDto?>(null);

            var converted = migrateType == "new_to_old"
                ? "Phường 4, Quận 3, Thành phố Hồ Chí Minh"
                : "Phường Bàn Cờ, Thành phố Hồ Chí Minh";

            return Task.FromResult<ConvertAddressResultDto?>(new ConvertAddressResultDto(
                InputAddress: address,
                ConvertedAddress: converted,
                MigrateType: migrateType));
        }

        public Task<GeocodeResultDto?> ReverseGeocodeAsync(
            double latitude,
            double longitude,
            CancellationToken cancellationToken = default)
        {
            if (ShouldFail)
                return Task.FromResult<GeocodeResultDto?>(null);

            return Task.FromResult<GeocodeResultDto?>(new GeocodeResultDto(
                Latitude: latitude,
                Longitude: longitude,
                InputAddress: $"{latitude},{longitude}",
                FormattedAddress: "86 Đường Cao Thắng, Phường Bàn Cờ, Thành phố Hồ Chí Minh",
                OldFormattedAddress: "86 Đường Cao Thắng, Phường 4, Quận 3, Thành phố Hồ Chí Minh"));
        }

        public Task<double> CalculateDistanceKmAsync(
            double lat1,
            double lon1,
            double lat2,
            double lon2,
            CancellationToken cancellationToken = default) => Task.FromResult(0.0);
    }
}
