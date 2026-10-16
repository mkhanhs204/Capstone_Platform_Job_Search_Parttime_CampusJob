using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Users.DTOs;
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

    public UsersController(GetUserAccountsHandler handler)
    {
        _handler = handler;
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
}