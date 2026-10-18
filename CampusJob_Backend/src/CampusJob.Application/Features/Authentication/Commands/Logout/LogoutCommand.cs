namespace CampusJob.Application.Features.Authentication.Commands.Logout
{
    public class LogoutCommand
    {
        public string UserId { get; set; } = string.Empty;
        public string? SessionId { get; set; }
        public bool LogoutAllDevices { get; set; } = false;
    }
}
