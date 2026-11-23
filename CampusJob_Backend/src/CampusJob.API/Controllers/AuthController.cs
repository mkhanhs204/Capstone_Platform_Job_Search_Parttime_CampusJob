using CampusJob.Application.Features.Authentication.Commands.ChangePassword;
using CampusJob.Application.Features.Authentication.Commands.ForgotPassword;
using CampusJob.Application.Features.Authentication.Commands.Login;
using CampusJob.Application.Features.Authentication.Commands.Logout;
using CampusJob.Application.Features.Authentication.Commands.RefreshToken;
using CampusJob.Application.Features.Authentication.Commands.Register;
using CampusJob.Application.Features.Authentication.Commands.ResendOtp;
using CampusJob.Application.Features.Authentication.Commands.ResetPassword;
using CampusJob.Application.Features.Authentication.Commands.SendPhoneOtp;
using CampusJob.Application.Features.Authentication.Commands.VerifyEmailOtp;
using CampusJob.Application.Features.Authentication.Commands.VerifyPhoneOtp;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using CampusJob.API.Services;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly RegisterHandler _registerHandler;
    private readonly VerifyEmailOtpHandler _verifyEmailOtpHandler;
    private readonly ResendOtpHandler _resendOtpHandler;
    private readonly SendPhoneOtpHandler? _sendPhoneOtpHandler;
    private readonly VerifyPhoneOtpHandler? _verifyPhoneOtpHandler;
    private readonly LoginHandler _loginHandler;
    private readonly LogoutHandler _logoutHandler;
    private readonly RefreshTokenHandler _refreshTokenHandler;
    private readonly ForgotPasswordHandler _forgotPasswordHandler;
    private readonly ResetPasswordHandler _resetPasswordHandler;
    private readonly ChangePasswordHandler _changePasswordHandler;

    private const string RefreshTokenCookieName = "__Host-cjs_rt";

    public AuthController(
        RegisterHandler registerHandler,
        VerifyEmailOtpHandler verifyEmailOtpHandler,
        ResendOtpHandler resendOtpHandler,
        LoginHandler loginHandler,
        LogoutHandler logoutHandler,
        RefreshTokenHandler refreshTokenHandler,
        ForgotPasswordHandler forgotPasswordHandler,
        ResetPasswordHandler resetPasswordHandler,
        ChangePasswordHandler changePasswordHandler,
        SendPhoneOtpHandler? sendPhoneOtpHandler = null,
        VerifyPhoneOtpHandler? verifyPhoneOtpHandler = null)
    {
        _registerHandler = registerHandler;
        _verifyEmailOtpHandler = verifyEmailOtpHandler;
        _resendOtpHandler = resendOtpHandler;
        _loginHandler = loginHandler;
        _logoutHandler = logoutHandler;
        _refreshTokenHandler = refreshTokenHandler;
        _forgotPasswordHandler = forgotPasswordHandler;
        _resetPasswordHandler = resetPasswordHandler;
        _changePasswordHandler = changePasswordHandler;
        _sendPhoneOtpHandler = sendPhoneOtpHandler;
        _verifyPhoneOtpHandler = verifyPhoneOtpHandler;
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

    [HttpPost("send-phone-otp")]
    [AllowAnonymous]
    public async Task<IActionResult> SendPhoneOtp([FromBody] SendPhoneOtpCommand command, CancellationToken cancellationToken)
    {
        var result = await _sendPhoneOtpHandler!.HandleAsync(command, cancellationToken);
        return Ok(new { Message = result.Value });
    }

    [HttpPost("verify-phone")]
    [AllowAnonymous]
    public async Task<IActionResult> VerifyPhone([FromBody] VerifyPhoneOtpCommand command, CancellationToken cancellationToken)
    {
        var result = await _verifyPhoneOtpHandler!.HandleAsync(command, cancellationToken);
        return Ok(new { Message = result.Value });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginCommand command, CancellationToken cancellationToken)
    {
        var result = await _loginHandler.HandleAsync(command, cancellationToken);
        var data = result.Value;

        HttpContext.Features.Set(new AuditActor(data.User.Id, data.User.Email ?? data.User.FullName ?? data.User.Username));

        SetNoStoreHeaders();
        SetRefreshTokenCookie(data.RefreshToken, data.RefreshTokenExpiresAtUtc);

        var isMobile = string.Equals(command.ClientType?.Trim(), "MOBILE", StringComparison.OrdinalIgnoreCase);
        return Ok(new
        {
            data.AccessToken,
            RefreshToken = isMobile ? data.RefreshToken : null,
            data.ExpiresInSeconds,
            data.User
        });
    }

    [HttpPost("refresh-token")]
    [AllowAnonymous]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenCommand? bodyCommand, CancellationToken cancellationToken)
    {
        var rawRefreshToken = Request.Cookies[RefreshTokenCookieName];
        var isFromCookie = !string.IsNullOrWhiteSpace(rawRefreshToken);

        if (!isFromCookie)
        {
            rawRefreshToken = bodyCommand?.RefreshToken ?? string.Empty;
        }

        var result = await _refreshTokenHandler.HandleAsync(
            new RefreshTokenCommand { RefreshToken = rawRefreshToken! },
            cancellationToken);

        var data = result.Value;
        SetNoStoreHeaders();
        SetRefreshTokenCookie(data.RefreshToken, data.RefreshTokenExpiresAtUtc);

        return Ok(new
        {
            data.AccessToken,
            RefreshToken = isFromCookie ? null : data.RefreshToken,
            data.ExpiresInSeconds,
            data.User
        });
    }

    private void SetNoStoreHeaders()
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";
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

    private void DeleteRefreshTokenCookie()
    {
        Response.Cookies.Delete(RefreshTokenCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/"
        });
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var sessionId = User.FindFirstValue("sid");

        var result = await _logoutHandler.HandleAsync(new LogoutCommand
        {
            SessionId = sessionId,
            LogoutAllDevices = false
        }, cancellationToken);

        SetNoStoreHeaders();
        DeleteRefreshTokenCookie();
        return Ok(new { Message = result.Value });
    }

    [HttpPost("logout-all")]
    [Authorize]
    public async Task<IActionResult> LogoutAll(CancellationToken cancellationToken)
    {
        var result = await _logoutHandler.HandleAsync(new LogoutCommand
        {
            LogoutAllDevices = true
        }, cancellationToken);

        SetNoStoreHeaders();
        DeleteRefreshTokenCookie();
        return Ok(new { Message = result.Value });
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordCommand command, CancellationToken cancellationToken)
    {
        var result = await _forgotPasswordHandler.HandleAsync(command, cancellationToken);
        return Ok(new { Message = result.Value });
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        var result = await _resetPasswordHandler.HandleAsync(command, cancellationToken);
        SetNoStoreHeaders();
        DeleteRefreshTokenCookie();
        return Ok(new { Message = result.Value });
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordCommand command, CancellationToken cancellationToken)
    {
        var isFromCookie = !string.IsNullOrWhiteSpace(Request.Cookies[RefreshTokenCookieName]);
        var result = await _changePasswordHandler.HandleAsync(command, cancellationToken);
        var value = result.Value;

        SetNoStoreHeaders();
        if (value.StayedSignedIn && !string.IsNullOrEmpty(value.RefreshToken))
        {
            SetRefreshTokenCookie(value.RefreshToken, value.RefreshTokenExpiresAtUtc ?? DateTime.UtcNow.AddDays(7));
        }
        else
        {
            DeleteRefreshTokenCookie();
        }

        // Hide raw RefreshToken from Web clients (delivered exclusively via __Host-cjs_rt HttpOnly cookie)
        if (isFromCookie)
        {
            return Ok(value with { RefreshToken = null });
        }

        return Ok(value);
    }
}
