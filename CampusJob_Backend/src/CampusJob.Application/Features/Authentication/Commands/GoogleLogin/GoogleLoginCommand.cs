namespace CampusJob.Application.Features.Authentication.Commands.GoogleLogin;

public sealed record GoogleLoginCommand(
    string IdToken,
    string? ClientType = "WEB",
    string? AuthProvider = null);

public sealed record CompleteGoogleLoginCommand(
    string Ticket,
    string? FullName = null,
    bool AgreeTerms = false,
    string? Password = null,
    string? ClientType = "WEB",
    string? BindingToken = null,
    string? Username = null,
    string? PhoneNumber = null,
    string? AccountType = null,
    string? CompanyName = null);
