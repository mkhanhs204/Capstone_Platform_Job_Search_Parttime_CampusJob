using CampusJob.Application.Features.Community.Commands.CreatePost;
using CampusJob.Application.Features.Community.DTOs;
using CampusJob.Application.Features.Community.Queries.GetCommunityPosts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace CampusJob.API.Controllers
{
    [ApiController]
    public class CommunityPostsController:ControllerBase
    {
        private readonly GetCommunityPostsHandler _handler;
        private readonly CreatePostHandler _createPostHandler;
        public CommunityPostsController(GetCommunityPostsHandler handler, CreatePostHandler createPostHandler)
        {
            _handler = handler;
            _createPostHandler = createPostHandler;
        }
        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult<CommunityPostsResponseDto>> Get ([FromQuery] GetCommunityPostsQuery query, CancellationToken cancellation = default)
        {
            var result = await _handler.HandleAsync(query, cancellation);
            return Ok(result.Value);
        }
        [HttpPost]
        [Authorize]
        public async Task<ActionResult<CommunityPostsResponseDto>> Post([FromBody] CreatePostCommand create, CancellationToken cancellation)
        {
            var currentUserId =
                    User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirstValue("sub");

            if (string.IsNullOrWhiteSpace(currentUserId))
            {
                return Unauthorized();
            }

            var result = await _createPostHandler.HandleAsync(create,currentUserId, cancellation);
            if (result.IsFailure)
            {
                return BadRequest(new { Message = result.Error });
            }
            return StatusCode(StatusCodes.Status201Created,new {Id = result.Value});
        }
    }
}
