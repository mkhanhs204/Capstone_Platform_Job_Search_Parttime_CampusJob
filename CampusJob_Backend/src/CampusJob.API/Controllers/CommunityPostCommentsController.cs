using System.Security.Claims;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Community.Commands.CreateComment;
using CampusJob.Application.Features.Community.Commands.UpdateComment;
using CampusJob.Application.Features.Community.Commands.DeleteComment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CampusJob.Application.Features.Community.Queries.GetPostComments;

namespace CampusJob.API.Controllers;

[ApiController]
[Authorize]
[Route("api/community/posts/{postId:long}/comments")]
public sealed class CommunityPostCommentsController : ControllerBase
{
    private readonly CreateCommentHandler _createHandler;
    private readonly UpdateCommentHandler _updateHandler;
    private readonly DeleteCommentHandler _deleteHandler;
    private readonly GetPostCommentsHandler _getPostCommentsHandler;
    public CommunityPostCommentsController(CreateCommentHandler createHandler, UpdateCommentHandler updateHandler, DeleteCommentHandler deleteHandler,GetPostCommentsHandler getPostCommentsHandler)
    {
        _createHandler = createHandler;
        _updateHandler = updateHandler;
        _deleteHandler = deleteHandler;
        _getPostCommentsHandler = getPostCommentsHandler;
    }

    private string CurrentUserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? User.FindFirstValue("sub")
        ?? throw new AppException(ErrorCode.AuthenticationRequired);

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Create(long postId, [FromBody] CreateCommentCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _createHandler.HandleAsync(postId, command, CurrentUserId, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new { Id = result.Value });
    }

    [HttpPut("{commentId:long}")]
    [Authorize]
    public async Task<IActionResult> Update(long postId, long commentId,
        [FromBody] UpdateCommentCommand command, CancellationToken cancellationToken)
    {
        await _updateHandler.HandleAsync(postId, commentId, command, CurrentUserId, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{commentId:long}")]
    [Authorize]
    public async Task<IActionResult> Delete(long postId, long commentId, CancellationToken cancellationToken)
    {
        await _deleteHandler.HandleAsync(postId, commentId, CurrentUserId, cancellationToken);
        return NoContent();
    }
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Get(long postId, [FromQuery] GetPostCommentsQuery query, CancellationToken cancellationToken)
    {
        var response =await _getPostCommentsHandler.HandleAsync(postId, query, cancellationToken);
        return Ok(response);
    }
}
