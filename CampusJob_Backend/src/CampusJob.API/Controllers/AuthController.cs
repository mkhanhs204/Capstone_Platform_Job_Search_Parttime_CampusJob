using CampusJob.Application.Features.Authentication.Commands.Login;
using CampusJob.Application.Features.Authentication.Commands.Logout;
using CampusJob.Application.Features.Authentication.Commands.Register;
using CampusJob.Application.Features.Authentication.Commands.ResendOtp;
using CampusJob.Application.Features.Authentication.Commands.VerifyEmailOtp;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
namespace CampusJob.API.Controllers;
[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly RegisterHandler _registerHandler;
    private readonly VerifyEmailOtpHandler _verifyEmailOtpHandler;
    private readonly ResendOtpHandler _resendOtpHandler;
    private readonly LoginHandler _loginHandler;
    private readonly LogoutHandler _logoutHandler;

    private const string RefreshTokenCookieName = "__Host-cjs_rt";

    public AuthController(RegisterHandler registerHandler, VerifyEmailOtpHandler verifyEmailOtpHandler, ResendOtpHandler resendOtpHandler, LoginHandler loginHandler, LogoutHandler logoutHandler)
    {
        _registerHandler = registerHandler;
        _verifyEmailOtpHandler = verifyEmailOtpHandler;
        _resendOtpHandler = resendOtpHandler;
        _loginHandler = loginHandler;
        _logoutHandler = logoutHandler;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterCommand command, CancellationToken cancellationToken)
    {
        var result = await _registerHandler.HandleAsync(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [HttpPost("verify-email")]
    [AllowAnonymous]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailOtpCommand command, CancellationToken cancellationToken)
    {
        var result = await _verifyEmailOtpHandler.HandleAsync(command, cancellationToken);
        return Ok(new { Message = result.Value });
    }

    [HttpPost("resend-otp")]
    [AllowAnonymous]
    public async Task<IActionResult> ResendOtp([FromBody] ResendOtpCommand command, CancellationToken cancellationToken)
    {
        var result = await _resendOtpHandler.HandleAsync(command, cancellationToken);
        return Ok(new { Message = result.Value });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginCommand command, CancellationToken cancellationToken)
    {
        var result = await _loginHandler.HandleAsync(command, cancellationToken);
        var data = result.Value;

        SetRefreshTokenCookie(data.RefreshToken, data.RefreshTokenExpiresAtUtc);

        var isMobile = string.Equals(command.ClientType, "MOBILE", StringComparison.OrdinalIgnoreCase);
        return Ok(new
        {
            data.AccessToken,
            RefreshToken = isMobile ? data.RefreshToken : null,
            data.ExpiresInSeconds,
            data.User
        });
    }

    private void SetRefreshTokenCookie(string refreshToken, DateTime expiresAtUtc)
    {
        Response.Cookies.Append(RefreshTokenCookieName, refreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Expires = expiresAtUtc
        });
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub") ?? string.Empty;
        var sessionId = User.FindFirstValue("sid");

        var result = await _logoutHandler.HandleAsync(new LogoutCommand
        {
            UserId = userId,
            SessionId = sessionId,
            LogoutAllDevices = false
        }, cancellationToken);

        Response.Cookies.Delete(RefreshTokenCookieName);
        return Ok(new { Message = result.Value });
    }

    [HttpPost("logout-all")]
    [Authorize]
    public async Task<IActionResult> LogoutAll(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub") ?? string.Empty;

        var result = await _logoutHandler.HandleAsync(new LogoutCommand
        {
            UserId = userId,
            LogoutAllDevices = true
        }, cancellationToken);

        Response.Cookies.Delete(RefreshTokenCookieName);
        return Ok(new { Message = result.Value });
    }

}