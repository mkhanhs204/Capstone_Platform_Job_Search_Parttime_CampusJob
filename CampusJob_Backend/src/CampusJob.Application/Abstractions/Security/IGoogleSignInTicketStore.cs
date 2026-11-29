namespace CampusJob.Application.Abstractions.Security;

public sealed record GoogleSignInTicket(
    GoogleIdentity Identity,
    string Purpose,
    string? UserId,
    DateTime ExpiresAtUtc,
    bool IsMobileFirebase = false);

public interface IGoogleSignInTicketStore
{
    Task<string> CreateAsync(GoogleSignInTicket ticket, string browserToken, CancellationToken cancellationToken = default);
    Task<GoogleSignInTicket?> ReadAsync(string ticket, string? browserToken, CancellationToken cancellationToken = default);
    Task<bool> ConsumeAsync(string ticket, string? browserToken, CancellationToken cancellationToken = default);
}
