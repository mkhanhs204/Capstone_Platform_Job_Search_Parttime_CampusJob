using CampusJob.Application.Abstractions.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Authentication.Commands.GoogleLogin;
using CampusJob.Application.Features.Authentication.DTOs;
using CampusJob.Infrastructure.Integrations.Google;
using Microsoft.Extensions.Options;
using CampusJob.API.Services;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/auth/google")]
public sealed class GoogleAuthController(
    IGoogleLoginChallengeService challengeService,
    GoogleLoginHandler loginHandler,
    CompleteGoogleLoginHandler completeHandler,
    IOptions<GoogleAuthOptions> options) : ControllerBase
{
    private const string ChallengeCookieName = "__Host-cjs_google";

    [HttpPost("challenge")]
    [AllowAnonymous]
    public async Task<IActionResult> CreateChallenge(
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.ClientId)
            || options.Value.ClientId.Contains("your-client-id", StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.GoogleAuthNotConfigured);
        var challenge = await challengeService.CreateAsync(
            cancellationToken);

        Response.Headers["Cache-Control"] = "no-store";

        Response.Cookies.Append(
            ChallengeCookieName,
            challenge.BrowserToken,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/",
                Expires = new DateTimeOffset(challenge.ExpiresAtUtc)
            });

        return Ok(new
        {
            challenge.Nonce,
            challenge.ExpiresAtUtc,
            options.Value.ClientId
        });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] GoogleLoginCommand command, CancellationToken cancellationToken)
        => Respond(
            await loginHandler.HandleAsync(command, Request.Cookies[ChallengeCookieName], cancellationToken),
            string.Equals(command.ClientType?.Trim(), "MOBILE", StringComparison.OrdinalIgnoreCase));

    [HttpPost("complete")]
    [AllowAnonymous]
    public async Task<IActionResult> Complete([FromBody] CompleteGoogleLoginCommand command, CancellationToken cancellationToken)
    {
        var isMobile = string.Equals(command.ClientType?.Trim(), "MOBILE", StringComparison.OrdinalIgnoreCase);
        var bindingToken = Request.Cookies[ChallengeCookieName];
        if (string.IsNullOrWhiteSpace(bindingToken) && isMobile)
        {
            bindingToken = command.BindingToken;
        }
        return Respond(
            await completeHandler.HandleAsync(command, bindingToken, cancellationToken),
            isMobile);
    }

    private IActionResult Respond(GoogleSignInResultDto result, bool isMobile)
    {
        Response.Headers["Cache-Control"] = "no-store";
        if (result.Auth is { } auth)
        {
            HttpContext.Features.Set(new AuditActor(auth.User.Id, auth.User.Email ?? auth.User.FullName ?? auth.User.Username));
            Response.Cookies.Append("__Host-cjs_rt", auth.RefreshToken, new CookieOptions
            {
                HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/",
                Expires = new DateTimeOffset(auth.RefreshTokenExpiresAtUtc)
            });
            Response.Cookies.Delete(ChallengeCookieName, new CookieOptions
            {
                HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/"
            });
            if (isMobile)
            {
                return Ok(new
                {
                    result.Status,
                    Session = new
                    {
                        auth.AccessToken,
                        auth.RefreshToken,
                        auth.ExpiresInSeconds,
                        auth.User
                    }
                });
            }
            return Ok(new { result.Status, Session = new { auth.AccessToken, auth.ExpiresInSeconds, auth.User } });
        }
        if (result.Ticket is not null && Request.Cookies[ChallengeCookieName] is { } binding)
            Response.Cookies.Append(ChallengeCookieName, binding, new CookieOptions
            {
                HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/",
                Expires = new DateTimeOffset(result.ExpiresAtUtc!.Value)
            });
        if (isMobile && !string.IsNullOrWhiteSpace(result.BindingToken))
        {
            return Ok(new { result.Status, result.Ticket, result.BindingToken, result.Email, result.FullName, result.ExpiresAtUtc });
        }
        return Ok(new { result.Status, result.Ticket, result.Email, result.FullName, result.ExpiresAtUtc });
    }
}
