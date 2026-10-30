using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using Google.Apis.Auth;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Resend;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Infrastructure.Integrations.Google
{
    public sealed class GoogleTokenVerifier(IOptions<GoogleAuthOptions> options, ILogger<GoogleTokenVerifier> logger) : IGoogleTokenVerifier
    {
        private readonly GoogleAuthOptions _options = options.Value;

        public async Task<GoogleIdentity> VerifyAsync(string idToken, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(idToken))
                throw new AppException(ErrorCode.GoogleTokenInvalid);
            GoogleJsonWebSignature.Payload payload;
            try{
                var validationSettings = new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = [_options.ClientId]
                };
                payload = await GoogleJsonWebSignature.ValidateAsync(idToken, validationSettings)
                                                        .WaitAsync(TimeSpan.FromSeconds(_options.TimeoutSeconds), cancellationToken);

            }
            catch (InvalidJwtException)
            {
                throw new AppException(ErrorCode.GoogleTokenInvalid);
            }
            catch (HttpRequestException exception)
            {
                logger.LogWarning(exception, "Google ID token verification could not retrieve Google's signing certificates.");
                throw new AppException(ErrorCode.GoogleAuthUnavailable);
            }
            catch (TimeoutException)
            {
                logger.LogWarning("Google ID token verification exceeded its {TimeoutSeconds}s timeout.", _options.TimeoutSeconds);
                throw new AppException(ErrorCode.GoogleAuthUnavailable);
            }
            catch (OperationCanceledException)
                when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning("Google ID token verification was canceled by the provider.");
                throw new AppException(ErrorCode.GoogleAuthUnavailable);
            }
            if (string.IsNullOrWhiteSpace(payload.Subject)|| string.IsNullOrWhiteSpace(payload.Email))
            {
                throw new AppException(ErrorCode.GoogleTokenInvalid);
            }
            return new GoogleIdentity(
           Subject: payload.Subject,
           Email: payload.Email,
           EmailVerified: payload.EmailVerified,
           HostedDomain: payload.HostedDomain,
           FullName: payload.Name,
           AvatarUrl: payload.Picture,
           Nonce: payload.Nonce);
        }
    }
}
