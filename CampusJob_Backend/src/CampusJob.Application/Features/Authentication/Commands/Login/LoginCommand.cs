namespace CampusJob.Application.Features.Authentication.Commands.Login
{
    public class LoginCommand
    {
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string ClientType { get; set; } = "WEB"; // "WEB" hoặc "MOBILE"
    }
}
