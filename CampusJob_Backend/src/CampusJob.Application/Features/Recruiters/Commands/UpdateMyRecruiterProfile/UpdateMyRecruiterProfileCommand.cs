namespace CampusJob.Application.Features.Recruiters.Commands.UpdateMyRecruiterProfile;

public record UpdateMyRecruiterProfileCommand(
    string CompanyName,
    string? CompanyAddress,
    string? Description,
    string? WebsiteUrl,
    string? LogoUrl = null,
    string? EmployerType = null,
    string? ContactPhone = null,
    string? ContactEmail = null,
    double? Latitude = null,
    double? Longitude = null
);
