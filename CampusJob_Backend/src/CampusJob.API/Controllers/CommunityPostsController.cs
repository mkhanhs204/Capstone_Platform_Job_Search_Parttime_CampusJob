using CampusJob.Application.Common.Exceptions;
using CampusJob.API.Contracts.Community;
using CampusJob.Application.Features.Community.Commands.CreatePost;
using CampusJob.Application.Features.Community.Commands.DeletePost;
using CampusJob.Application.Features.Community.Commands.DetailPost;
using CampusJob.Application.Features.Community.Commands.LikePost;
using CampusJob.Application.Features.Community.Commands.UnlikePost;
using CampusJob.Application.Features.Community.Commands.UpdatePost;
using CampusJob.Application.Features.Community.DTOs;
using CampusJob.Application.Features.Community.Queries.GetCommunityPosts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace CampusJob.API.Controllers
{
    [ApiController]
    [Route("api/community/posts")]

    public class CommunityPostsController:ControllerBase
    {
        private readonly GetCommunityPostsHandler _handler;
        private readonly CreatePostHandler _createPostHandler;
        private readonly UpdatePostHandler _updatePostHandler;
        private readonly DeletePostHandler _deletePostHandler;
        private readonly LikePostHandler _likePostHandler;
        private readonly UnlikePostHandler _unlikePostHandler;
        private readonly DetailJobHandler _detailJobHandler;
        public CommunityPostsController(
            GetCommunityPostsHandler handler, 
            CreatePostHandler createPostHandler,
            UpdatePostHandler updatePostHandler,
            DeletePostHandler deletePostHandler,
            LikePostHandler likePostHandler,
            UnlikePostHandler unlikePostHandler,
            DetailJobHandler detailJobHandler)
        {
            _handler = handler;
            _createPostHandler = createPostHandler;
            _updatePostHandler = updatePostHandler;
            _deletePostHandler = deletePostHandler;
            _likePostHandler = likePostHandler;
            _unlikePostHandler = unlikePostHandler;
            _detailJobHandler = detailJobHandler;
        }
        private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)
       ?? User.FindFirstValue("sub")
       ?? throw new AppException(ErrorCode.AuthenticationRequired);
        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult<CommunityPostsResponseDto>> Get ([FromQuery] GetCommunityPostsQuery query, CancellationToken cancellation = default)
        {

            var canManage = User.IsInRole("MANAGER") || User.IsInRole("ADMIN");
            var result = await _handler.HandleAsync(query, canManage, cancellation);
            if (result.IsFailure)
            {
                return BadRequest(new { Message = result.Error });
            }
            return Ok(result.Value);
        }
        [HttpGet("{id:long}")]
        [AllowAnonymous]
        public async Task<ActionResult<PostItemDto>> GetById(long postId, CancellationToken cancellation = default)
        {

            var result = await _detailJobHandler.HandleAsync(postId, cancellation);
            if (result.IsFailure)
            {
                return BadRequest(new { Message = result.Error });
            }
            return Ok(result.Value);
        }
        [HttpPost]
        [Authorize]
        public async Task<ActionResult> Post([FromBody] CreatePostRequest request, CancellationToken cancellation)
        {
           

            if (string.IsNullOrWhiteSpace(CurrentUserId))
            {
                return Unauthorized();
            }

            var command = new CreatePostCommand
            {
                Content = request.Content,
                Type = request.Type
            };
            var result = await _createPostHandler.HandleAsync(command, CurrentUserId, cancellation);
            if (result.IsFailure)
            {
                return BadRequest(new { Message = result.Error });
            }
            return StatusCode(StatusCodes.Status201Created,new {Id = result.Value});
        }
        [HttpPut("{id:long}")]
        [Authorize]
        public async Task<ActionResult> Update(long id, [FromBody] UpdatePostRequest request, CancellationToken cancellationToken)
        {
            var currentUserId =
                   User.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? User.FindFirstValue("sub");

            if (string.IsNullOrWhiteSpace(CurrentUserId))
            {
                return Unauthorized();
            }
            var command = new UpdatePostCommand
            {
                Content = request.Content,
                Type = request.Type
            };
            var result = await _updatePostHandler.HandleAsync(id, command, CurrentUserId, cancellationToken);
            if (result.IsFailure)
            {
                return BadRequest(new { Message = result.Error });
            }
            return NoContent();
        }
        [HttpDelete("{id:long}")]
        [Authorize]
        public async Task<ActionResult> Delete(long id,CancellationToken cancellationToken) {
           
            if (string.IsNullOrWhiteSpace(CurrentUserId))
            {
                return Unauthorized();
            }
            var result =await _deletePostHandler.HandleAsync(id, CurrentUserId, cancellationToken);
            if (result.IsFailure)
            {
                return BadRequest(new { Message = result.Error });
            }

            return NoContent();
        }
        [HttpPut("{id:long}/like")]
        [Authorize]
        public async Task<ActionResult> Like(long id, CancellationToken cancellationToken)
        {
           

            if (string.IsNullOrWhiteSpace(CurrentUserId))
            {
                return Unauthorized();
            }
            var result = await _likePostHandler.HandleAsync(id, CurrentUserId, cancellationToken);
            if (result.IsFailure)
            {
                return BadRequest(new { Message = result.Error });
            }

            return NoContent();
        }
        [HttpDelete("{id:long}/unlike")]
        [Authorize]
        public async Task<ActionResult> Unlike(long id, CancellationToken cancellationToken)
        {
        

            if (string.IsNullOrWhiteSpace(CurrentUserId))
            {
                return Unauthorized();
            }
            var result = await _unlikePostHandler.HandleAsync(id, CurrentUserId, cancellationToken);
            if (result.IsFailure)
            {
                return BadRequest(new { Message = result.Error });
            }

            return NoContent();
        }
    }
}
