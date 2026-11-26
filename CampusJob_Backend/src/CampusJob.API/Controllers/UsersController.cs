using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Users.Commands.CreateUserAccount;
using CampusJob.Application.Features.Users.Commands.UpdateUserAccountStatus;
using CampusJob.Application.Features.Users.DTOs;
using CampusJob.Application.Features.Users.Queries.GetUserAccountDetail;
using CampusJob.Application.Features.Users.Queries.GetUserAccounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly GetUserAccountsHandler _handler;
    private readonly CreateUserAccountHandler _createHandler;
    private readonly GetUserAccountDetailHandler _detailHandler;
    private readonly UpdateUserAccountStatusHandler _updateStatusHandler;

    public UsersController(
        GetUserAccountsHandler handler,
        CreateUserAccountHandler createHandler,
        GetUserAccountDetailHandler detailHandler,
        UpdateUserAccountStatusHandler updateStatusHandler)
    {
        _handler = handler;
        _createHandler = createHandler;
        _detailHandler = detailHandler;
        _updateStatusHandler = updateStatusHandler;
    }

    [HttpGet]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<PaginatedResult<UserAccountDto>>> GetAccounts(
        [FromQuery] GetUserAccountsQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _handler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }

    [HttpPost]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> CreateAccount(
        [FromBody] CreateUserAccountCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _createHandler.HandleAsync(command, cancellationToken);

        return StatusCode(StatusCodes.Status201Created, new
        {
            Id = result.Value!.Id,
            AccountStatus = "PENDING_VERIFICATION",
            VerificationEmailSent = result.Value.VerificationEmailSent,
            Message = result.Value.VerificationEmailSent
                ? "User account created successfully. Verification OTP has been sent to the user's email."
                : "User account created in pending verification status, but the verification email could not be sent."
        });
    }

    [HttpGet("{id}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<UserAccountDetailDto>> GetAccountDetail(
        [FromRoute] string id,
        CancellationToken cancellationToken)
    {
        var result = await _detailHandler.HandleAsync(
            new GetUserAccountDetailQuery(id),
            cancellationToken
        );

        return Ok(result.Value);
    }

    [HttpPatch("{id}/status")]
    [Authorize(Roles = "ADMIN,MANAGER")]
    public async Task<IActionResult> UpdateAccountStatus(
        [FromRoute] string id,
        [FromBody] UpdateUserAccountStatusCommand command,
        CancellationToken cancellationToken)
    {
        command = command with { UserId = id };
        await _updateStatusHandler.HandleAsync(command, cancellationToken);
        return NoContent();
    }
}
