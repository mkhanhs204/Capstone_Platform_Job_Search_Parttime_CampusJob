namespace CampusJob.Application.Abstractions.Security;

public interface IGoogleTokenVerifier
{
    Task<GoogleIdentity> VerifyAsync(
        string idToken,
        CancellationToken cancellationToken = default);
}