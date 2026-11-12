namespace CampusJob.Application.Features.JobSeekers.Commands.UpdateAddress;

public record UpdateAddressCommand(
    string Address,
    double? Latitude = null,
    double? Longitude = null
);
