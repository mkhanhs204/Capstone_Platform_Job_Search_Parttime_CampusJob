using System.Security.Cryptography;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Authentication.DTOs;
using CampusJob.Application.Features.Authentication.Services;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Authentication.Commands.GoogleLogin;

public sealed class GoogleLoginHandler(
    IGoogleTokenVerifier verifier,
    IGoogleLoginChallengeService challenges,
    IGoogleSignInTicketStore tickets,
    IGoogleAccountRepository googleAccounts,
    IUserRepository users,
    ITokenService tokens,
    IAuthSessionService sessions)
{
    public async Task<GoogleSignInResultDto> HandleAsync(
        GoogleLoginCommand command, string? browserToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.IdToken) || command.IdToken.Length > 16000)
            throw new AppException(ErrorCode.GoogleTokenInvalid);

        var clientType = AuthSignIn.NormalizeClientType(command.ClientType);
        var isMobileFirebase = clientType == "MOBILE"
            && string.Equals(command.AuthProvider?.Trim(), "FIREBASE", StringComparison.OrdinalIgnoreCase);

        GoogleIdentity identity;
        string ticketBindingToken;
        if (isMobileFirebase)
        {
            identity = await verifier.VerifyFirebaseAsync(command.IdToken, cancellationToken);
            if (string.IsNullOrWhiteSpace(identity.Subject) || identity.Subject.Length > 255
                || !AuthValidationRules.IsValidEmail(identity.Email) || !identity.EmailVerified)
                throw new AppException(ErrorCode.GoogleTokenInvalid);

            ticketBindingToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        }
        else
        {
            identity = await verifier.VerifyAsync(command.IdToken, cancellationToken);
            if (string.IsNullOrWhiteSpace(identity.Subject) || identity.Subject.Length > 255
                || !AuthValidationRules.IsValidEmail(identity.Email) || !identity.EmailVerified)
                throw new AppException(ErrorCode.GoogleTokenInvalid);

            if (!await challenges.ConsumeAsync(browserToken, identity.Nonce, cancellationToken))
                throw new AppException(ErrorCode.GoogleTokenInvalid);

            ticketBindingToken = browserToken!;
        }

        var user = await googleAccounts.GetBySubjectWithRoleAsync(identity.Subject, cancellationToken);
        if (user is not null)
        {
            AuthSignIn.EnsureAllowedForClient(user, clientType);
            if (user.AccountStatus == AccountStatus.PendingVerification)
                return new("VERIFY_EMAIL", Email: user.Email);
            return new("AUTHENTICATED", Auth: await AuthSignIn.CreateAsync(
                user, clientType, tokens, sessions, cancellationToken));
        }

        var email = identity.Email.Trim().ToLowerInvariant();
        var existing = await users.GetByEmailWithRoleAsync(email, cancellationToken);
        if (existing is not null)
        {
            AuthSignIn.EnsureActive(existing);
            AuthSignIn.EnsureAllowedForClient(existing, clientType);
            if (!string.IsNullOrEmpty(existing.GoogleSubject))
                throw new AppException(ErrorCode.GoogleAccountAlreadyLinked);
        }

        var purpose = existing is null ? "REGISTER_REQUIRED" : "LINK_REQUIRED";
        var expiresAt = DateTime.UtcNow.AddMinutes(5);
        var ticket = await tickets.CreateAsync(new GoogleSignInTicket(
            identity with { Email = email }, purpose, existing?.Id, expiresAt, isMobileFirebase), ticketBindingToken, cancellationToken);
        var name = identity.FullName?.Trim();
        if (name?.Length > AuthValidationRules.MaxFullNameLength)
            name = name[..AuthValidationRules.MaxFullNameLength];
        return new(
            purpose,
            Ticket: ticket,
            Email: email,
            FullName: name,
            ExpiresAtUtc: expiresAt,
            BindingToken: isMobileFirebase ? ticketBindingToken : null);
    }
}
