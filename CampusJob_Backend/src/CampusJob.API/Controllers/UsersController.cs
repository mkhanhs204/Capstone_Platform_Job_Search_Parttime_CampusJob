using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Users.Commands.CreateUserAccount;
using CampusJob.Application.Features.Users.Commands.UpdateUserAccount;
using CampusJob.Application.Features.Users.Commands.UpdateUserAccountStatus;
using CampusJob.Application.Features.Users.DTOs;
using CampusJob.Application.Features.Users.Queries.GetUserAccountDetail;
using CampusJob.Application.Features.Users.Queries.GetUserAccounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = "ADMIN")]
public class UsersController : ControllerBase
{
    private readonly GetUserAccountsHandler _handler;
    private readonly CreateUserAccountHandler _createHandler;
    private readonly GetUserAccountDetailHandler _detailHandler;
    private readonly UpdateUserAccountHandler _updateHandler;
    private readonly UpdateUserAccountStatusHandler _updateStatusHandler;

    public UsersController(
        GetUserAccountsHandler handler,
        CreateUserAccountHandler createHandler,
        GetUserAccountDetailHandler detailHandler,
        UpdateUserAccountHandler updateHandler,
        UpdateUserAccountStatusHandler updateStatusHandler)
    {
        _handler = handler;
        _createHandler = createHandler;
        _detailHandler = detailHandler;
        _updateHandler = updateHandler;
        _updateStatusHandler = updateStatusHandler;
    }

    [HttpGet]
    public async Task<ActionResult<PaginatedResult<UserAccountDto>>> GetAccounts(
        [FromQuery] GetUserAccountsQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _handler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }

    [HttpPost]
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

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateAccount(
        [FromRoute] string id,
        [FromBody] UpdateUserAccountCommand command,
        CancellationToken cancellationToken)
    {
        command = command with { UserId = id };
        await _updateHandler.HandleAsync(command, cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id}/status")]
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
