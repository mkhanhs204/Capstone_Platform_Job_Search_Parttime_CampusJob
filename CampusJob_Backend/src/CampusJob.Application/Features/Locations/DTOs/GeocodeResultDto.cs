namespace CampusJob.Application.Features.Locations.DTOs;

public record GeocodeResultDto(
    double Latitude,
    double Longitude,
    string InputAddress,
    string? FormattedAddress = null,
    string? OldFormattedAddress = null,
    bool IsFallback = false
);
