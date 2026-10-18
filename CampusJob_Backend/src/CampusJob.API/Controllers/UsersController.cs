using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Users.DTOs;
using CampusJob.Application.Features.Users.Queries.GetUserAccounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CampusJob.Application.Features.Users.Commands.CreateUserAccount;
namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly GetUserAccountsHandler _handler;
    private readonly CreateUserAccountHandler _createHandler;

    public UsersController(GetUserAccountsHandler handler,CreateUserAccountHandler createHandler)
    {
        _handler = handler;
        _createHandler = createHandler;
    }

    [HttpGet]
    public async Task<ActionResult<PaginatedResult<UserAccountDto>>> GetAccounts(
        [FromQuery] GetUserAccountsQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _handler.HandleAsync(
            query,
            cancellationToken
        );

        return Ok(result.Value);
    }


    [HttpPost]
    public async Task<IActionResult> CreateAccount(
    [FromBody] CreateUserAccountCommand command,
    CancellationToken cancellationToken)
    {
        var result = await _createHandler.HandleAsync(
            command,
            cancellationToken
        );

        if (result.IsFailure)
        {
            return BadRequest(new
            {
                Message = result.Error
            });
        }

        return StatusCode(StatusCodes.Status201Created, new
        {
            Id = result.Value,
            Message = "Tạo tài khoản thành công."
        });
    }
}