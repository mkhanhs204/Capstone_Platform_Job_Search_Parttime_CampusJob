using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Infrastructure.Integrations.Firebase;
using FirebaseAdmin.Auth;
using Google.Apis.Auth;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.Integrations.Google
{
    public sealed class GoogleTokenVerifier(
        IOptions<GoogleAuthOptions> options,
        FirebaseAppProvider firebaseAppProvider,
        ILogger<GoogleTokenVerifier> logger) : IGoogleTokenVerifier
    {
        private readonly GoogleAuthOptions _options = options.Value;

        public async Task<GoogleIdentity> VerifyAsync(string idToken, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(idToken))
                throw new AppException(ErrorCode.GoogleTokenInvalid);
            GoogleJsonWebSignature.Payload payload;
            try
            {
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
            if (string.IsNullOrWhiteSpace(payload.Subject) || string.IsNullOrWhiteSpace(payload.Email))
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

        public async Task<GoogleIdentity> VerifyFirebaseAsync(string firebaseIdToken, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(firebaseIdToken))
                throw new AppException(ErrorCode.GoogleTokenInvalid);

            var app = firebaseAppProvider.GetOrCreateApp();
            if (app is null)
            {
                logger.LogWarning("Firebase Admin SDK is not configured; cannot verify Mobile Firebase Google ID token.");
                throw new AppException(ErrorCode.GoogleAuthNotConfigured);
            }

            FirebaseToken decoded;
            try
            {
                var auth = FirebaseAuth.GetAuth(app);
                decoded = await auth.VerifyIdTokenAsync(firebaseIdToken, cancellationToken)
                    .WaitAsync(TimeSpan.FromSeconds(_options.TimeoutSeconds), cancellationToken);
            }
            catch (FirebaseAuthException exception)
                when (exception.AuthErrorCode == AuthErrorCode.CertificateFetchFailed)
            {
                logger.LogWarning(exception, "Firebase ID token verification could not retrieve Firebase signing certificates.");
                throw new AppException(ErrorCode.GoogleAuthUnavailable);
            }
            catch (FirebaseAuthException exception)
            {
                logger.LogWarning("Firebase ID token rejected ({AuthErrorCode}): {Message}", exception.AuthErrorCode, exception.Message);
                throw new AppException(ErrorCode.GoogleTokenInvalid);
            }
            catch (ArgumentException)
            {
                throw new AppException(ErrorCode.GoogleTokenInvalid);
            }
            catch (FormatException)
            {
                throw new AppException(ErrorCode.GoogleTokenInvalid);
            }
            catch (Newtonsoft.Json.JsonException)
            {
                throw new AppException(ErrorCode.GoogleTokenInvalid);
            }
            catch (HttpRequestException exception)
            {
                logger.LogWarning(exception, "Firebase ID token verification failed due to network error.");
                throw new AppException(ErrorCode.GoogleAuthUnavailable);
            }
            catch (TimeoutException)
            {
                logger.LogWarning("Firebase ID token verification exceeded its {TimeoutSeconds}s timeout.", _options.TimeoutSeconds);
                throw new AppException(ErrorCode.GoogleAuthUnavailable);
            }
            catch (OperationCanceledException)
                when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning("Firebase ID token verification was canceled by the provider.");
                throw new AppException(ErrorCode.GoogleAuthUnavailable);
            }

            return FirebaseGoogleClaimsExtractor.ExtractGoogleIdentity(decoded.Claims);
        }
    }
}
