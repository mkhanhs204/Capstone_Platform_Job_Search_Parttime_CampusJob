using System.Text.Json.Serialization;

namespace CampusJob.Application.Features.Authentication.Commands.Login;

public record LoginCommand
{
    private readonly string? _email;
    private readonly string? _usernameOrEmail;
    private readonly string? _username;

    [JsonPropertyName("email")]
    public string Email
    {
        get => !string.IsNullOrWhiteSpace(_email) ? _email : (!string.IsNullOrWhiteSpace(_usernameOrEmail) ? _usernameOrEmail! : (_username ?? string.Empty));
        init => _email = value;
    }

    [JsonPropertyName("username")]
    public string? Username
    {
        get => !string.IsNullOrWhiteSpace(_username) ? _username : (!string.IsNullOrWhiteSpace(_usernameOrEmail) ? _usernameOrEmail : _email);
        init => _username = value;
    }

    [JsonPropertyName("usernameOrEmail")]
    public string UsernameOrEmail
    {
        get => !string.IsNullOrWhiteSpace(_usernameOrEmail) ? _usernameOrEmail : (!string.IsNullOrWhiteSpace(_email) ? _email! : (_username ?? string.Empty));
        init => _usernameOrEmail = value;
    }

    public string Password { get; init; } = string.Empty;
    public string ClientType { get; init; } = "WEB";

    [JsonIgnore]
    public string Identifier =>
        !string.IsNullOrWhiteSpace(_usernameOrEmail) ? _usernameOrEmail.Trim() :
        !string.IsNullOrWhiteSpace(_email) ? _email.Trim() :
        !string.IsNullOrWhiteSpace(_username) ? _username.Trim() : string.Empty;
}
