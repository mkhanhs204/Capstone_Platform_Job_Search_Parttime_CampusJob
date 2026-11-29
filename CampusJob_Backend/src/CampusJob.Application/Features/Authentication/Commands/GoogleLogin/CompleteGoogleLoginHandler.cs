using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Authentication.DTOs;
using CampusJob.Application.Features.Authentication.Services;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Authentication.Commands.GoogleLogin;

public sealed class CompleteGoogleLoginHandler(
    IGoogleSignInTicketStore tickets,
    IGoogleAccountRepository googleAccounts,
    IUserRepository users,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    ITokenService tokens,
    IAuthSessionService sessions,
    IEmailSender emailSender)
{
    public async Task<GoogleSignInResultDto> HandleAsync(
        CompleteGoogleLoginCommand command, string? browserToken, CancellationToken cancellationToken = default)
    {
        var ticket = await tickets.ReadAsync(command.Ticket, browserToken, cancellationToken)
            ?? throw new AppException(ErrorCode.GoogleTicketInvalid);

        if (ticket.ExpiresAtUtc <= DateTime.UtcNow)
            throw new AppException(ErrorCode.GoogleTicketInvalid);

        var clientType = AuthSignIn.NormalizeClientType(command.ClientType);
        if (ticket.Purpose == "LINK_REQUIRED")
        {
            var user = await users.GetByIdWithRoleAsync(ticket.UserId!, cancellationToken)
                ?? throw new AppException(ErrorCode.InvalidCredentials);
            if (!string.Equals(user.Email, ticket.Identity.Email, StringComparison.OrdinalIgnoreCase))
                throw new AppException(ErrorCode.GoogleTicketInvalid);
            if (!await sessions.IsLoginAllowedAsync(user.Email, cancellationToken))
                throw new AppException(ErrorCode.LoginRateLimitExceeded);
            if (string.IsNullOrWhiteSpace(user.PasswordHash) || string.IsNullOrEmpty(command.Password)
                || !passwordHasher.VerifyPassword(command.Password, user.PasswordHash))
            {
                await sessions.RecordFailedLoginAsync(user.Email, cancellationToken);
                throw new AppException(ErrorCode.InvalidCredentials);
            }
            AuthSignIn.EnsureActive(user);
            AuthSignIn.EnsureAllowedForClient(user, clientType);
            await ConsumeAsync(command.Ticket, browserToken, cancellationToken);
            if (!await googleAccounts.TryLinkAsync(user.Id, ticket.Identity.Subject, cancellationToken))
                throw new AppException(ErrorCode.GoogleAccountAlreadyLinked);
            await sessions.ClearFailedLoginAsync(user.Email, cancellationToken);
            return new("AUTHENTICATED", Auth: await AuthSignIn.CreateAsync(user, clientType, tokens, sessions, cancellationToken));
        }

        if (ticket.Purpose != "REGISTER_REQUIRED")
            throw new AppException(ErrorCode.GoogleTicketInvalid);

        var accountType = command.AccountType?.Trim().ToUpperInvariant() ?? "JOBSEEKER";
        var generateNativeUsername = ticket.IsMobileFirebase && AuthSignIn.IsMobileClient(clientType)
            && command.AccountType is null && command.Username is null;
        var username = generateNativeUsername ? $"g_{Guid.NewGuid():N}"[..24] : command.Username?.Trim();
        AuthValidationRules.ValidateGoogleRegistration(command, username, accountType);

        if (await users.ExistsByEmailAsync(ticket.Identity.Email, cancellationToken))
            throw new AppException(ErrorCode.EmailAlreadyExists);
        if (await googleAccounts.GetBySubjectWithRoleAsync(ticket.Identity.Subject, cancellationToken) is not null)
            throw new AppException(ErrorCode.GoogleAccountAlreadyLinked);
        if (await users.ExistsByUsernameAsync(username!, cancellationToken))
            throw new AppException(ErrorCode.UsernameAlreadyExists);

        var phoneNumber = AuthValidationRules.NormalizeVietnamPhone(command.PhoneNumber);
        if (phoneNumber.Length > 0 && await users.ExistsByPhoneNumberAsync(phoneNumber, cancellationToken: cancellationToken))
            throw new AppException(ErrorCode.PhoneAlreadyExists);

        var role = await users.GetRoleByNameAsync(accountType, cancellationToken)
            ?? throw new AppException(ErrorCode.RoleNotFound);
        await ConsumeAsync(command.Ticket, browserToken, cancellationToken);

        var now = DateTime.UtcNow;
        var authoritativeEmail = ticket.Identity.EmailVerified
            && (ticket.Identity.Email.EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase)
                || !string.IsNullOrWhiteSpace(ticket.Identity.HostedDomain));
        var userId = Guid.NewGuid().ToString();
        var account = new User
        {
            Id = userId,
            Username = username!,
            Email = ticket.Identity.Email,
            GoogleSubject = ticket.Identity.Subject,
            PasswordHash = null,
            FullName = command.FullName!.Trim(),
            PhoneNumber = phoneNumber.Length > 0 ? phoneNumber : null,
            AvatarUrl = ticket.Identity.AvatarUrl is { Length: <= 255 } avatar
                && Uri.TryCreate(avatar, UriKind.Absolute, out var avatarUri)
                && avatarUri.Scheme == Uri.UriSchemeHttps ? avatar : null,
            AccountStatus = authoritativeEmail ? AccountStatus.Active : AccountStatus.PendingVerification,
            EmailVerifiedAtUtc = authoritativeEmail ? now : null,
            RoleId = role.Id,
            Role = role,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        await users.AddUserAsync(account, cancellationToken);
        await RegistrationProfile.AddAsync(users, userId, accountType, command.CompanyName, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (!authoritativeEmail)
        {
            var otp = await sessions.GenerateAndStoreOtpAsync(account.Email, OtpPurpose.EmailVerification, cancellationToken);
            await emailSender.SendOtpEmailAsync(account.Email, account.FullName, otp, OtpPurpose.EmailVerification, cancellationToken);
            return new("VERIFY_EMAIL", Email: account.Email);
        }
        return new("AUTHENTICATED", Auth: await AuthSignIn.CreateAsync(account, clientType, tokens, sessions, cancellationToken));
    }

    private async Task ConsumeAsync(string ticket, string? browserToken, CancellationToken cancellationToken)
    {
        if (!await tickets.ConsumeAsync(ticket, browserToken, cancellationToken))
            throw new AppException(ErrorCode.GoogleTicketInvalid);
    }
}
