namespace CampusJob.Application.Features.Authentication.Commands.GoogleLogin;

public sealed record GoogleLoginCommand(string IdToken, string? ClientType = "WEB");

public sealed record CompleteGoogleLoginCommand(
    string Ticket,
    string? FullName = null,
    bool AgreeTerms = false,
    string? Password = null,
    string? ClientType = "WEB");
