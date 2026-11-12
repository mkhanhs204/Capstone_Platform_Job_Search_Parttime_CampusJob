namespace CampusJob.Application.Features.JobSeekers.DTOs;

public sealed record AddressDto(
    string? Address,
    double Latitude,
    double Longitude
);
