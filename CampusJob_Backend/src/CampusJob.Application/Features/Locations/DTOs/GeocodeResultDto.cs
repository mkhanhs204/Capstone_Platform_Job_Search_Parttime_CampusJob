namespace CampusJob.Application.Features.Locations.DTOs;

public record GeocodeResultDto(
    double Latitude,
    double Longitude,
    string InputAddress
);
