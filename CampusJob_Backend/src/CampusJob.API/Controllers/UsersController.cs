using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Users.DTOs;
using CampusJob.Application.Features.Users.Queries.GetUserAccounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CampusJob.Application.Features.Users.Commands.CreateUserAccount;
using CampusJob.Application.Features.Users.Queries.GetUserAccountDetail;
using CampusJob.Application.Features.Users.Commands.UpdateUserAccount;
using CampusJob.Application.Features.Users.Commands.UpdateUserAccountStatus;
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

    public UsersController(GetUserAccountsHandler handler,CreateUserAccountHandler createHandler, GetUserAccountDetailHandler detailHandler, UpdateUserAccountHandler updateHandler, UpdateUserAccountStatusHandler updateStatusHandler)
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

    [HttpGet("{id}")]
    public async Task<ActionResult<UserAccountDetailDto>> GetAccountDetail([FromRoute] string id,CancellationToken cancellationToken)
    {
        var query = new GetUserAccountDetailQuery
        {
            UserId = id
        };

        var result = await _detailHandler.HandleAsync(
            query,
            cancellationToken
        );

        if (result.IsFailure)
        {
            return NotFound(new
            {
                Message = result.Error
            });
        }

        return Ok(result.Value);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateAccount([FromRoute] string id,[FromBody] UpdateUserAccountCommand command,CancellationToken cancellationToken)
    {
        // Luôn lấy ID tài khoản cần sửa từ URL
        command.UserId = id;

        var result = await _updateHandler.HandleAsync(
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

        return NoContent();
    }

    [HttpPatch("{id}/status")]
    public async Task<IActionResult> UpdateAccountStatus([FromRoute] string id,[FromBody] UpdateUserAccountStatusCommand command,CancellationToken cancellationToken)
    {
        // Dùng ID từ URL làm tài khoản cần cập nhật
        command.UserId = id;

        var result = await _updateStatusHandler.HandleAsync(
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

        return NoContent();
    }
}