namespace CampusJob.Application.Features.Locations.DTOs;

public record ConvertAddressResultDto(
    string InputAddress,
    string ConvertedAddress,
    string MigrateType
);
