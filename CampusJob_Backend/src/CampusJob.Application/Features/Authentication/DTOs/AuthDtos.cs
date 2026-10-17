namespace CampusJob.Application.Features.Authentication.DTOs
{
    public record RegisterResultDto(
    string UserId,
    string Email,
    string AccountStatus,
    string Message
);

}

