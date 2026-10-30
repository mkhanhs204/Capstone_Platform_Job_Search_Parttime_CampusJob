namespace CampusJob.Application.Abstractions.Security;

public sealed record GoogleLoginChallenge(
    string Nonce,
    string BrowserToken,
    DateTime ExpiresAtUtc);

public interface IGoogleLoginChallengeService
{
    Task<GoogleLoginChallenge> CreateAsync(
        CancellationToken cancellationToken = default);

    Task<bool> ConsumeAsync(
        string? browserToken,
        string? nonce,
        CancellationToken cancellationToken = default);
}