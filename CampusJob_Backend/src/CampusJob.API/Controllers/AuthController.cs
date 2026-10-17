using CampusJob.Application.Features.Authentication.Commands.Register;
using CampusJob.Application.Features.Authentication.Commands.ResendOtp;
using CampusJob.Application.Features.Authentication.Commands.VerifyEmailOtp;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace CampusJob.API.Controllers;
[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly RegisterHandler _registerHandler;
    private readonly VerifyEmailOtpHandler _verifyEmailOtpHandler;
    private readonly ResendOtpHandler _resendOtpHandler;
    public AuthController(RegisterHandler registerHandler, VerifyEmailOtpHandler verifyEmailOtpHandler, ResendOtpHandler resendOtpHandler)
    {
        _registerHandler = registerHandler;
        _verifyEmailOtpHandler = verifyEmailOtpHandler;
        _resendOtpHandler = resendOtpHandler;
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
}