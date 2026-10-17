namespace CampusJob.Application.Features.Authentication.Commands.Register
{
    public class RegisterCommand
    {
        public string FullName { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public string AccountType { get; set; } = "JOBSEEKER"; // Default to JOBSEEKER
        public string? CompanyName { get; set; } // Optional for Recruiters
        public string Password { get; set; } = string.Empty;
        public string ConfirmPassword { get; set; } = string.Empty;
        public bool AgreeTerms { get; set; } = false;

    }
}
