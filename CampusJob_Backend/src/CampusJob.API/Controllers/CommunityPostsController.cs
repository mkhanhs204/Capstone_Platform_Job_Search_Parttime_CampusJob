using CampusJob.API.Contracts.Community;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Community.Commands.CreatePost;
using CampusJob.Application.Features.Community.Commands.DeletePost;
using CampusJob.Application.Features.Community.Commands.DetailPost;
using CampusJob.Application.Features.Community.Commands.LikePost;
using CampusJob.Application.Features.Community.Commands.UnlikePost;
using CampusJob.Application.Features.Community.Commands.UpdatePost;
using CampusJob.Application.Features.Community.Commands.UploadPostImage;
using CampusJob.Application.Features.Community.DTOs;
using CampusJob.Application.Features.Community.Queries.GetCommunityPosts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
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
        private readonly DetailPostHandler _detailPostHandler;
        private readonly UploadPostImageHandler _uploadPostImageHandler;
        public CommunityPostsController(
            GetCommunityPostsHandler handler, 
            CreatePostHandler createPostHandler,
            UpdatePostHandler updatePostHandler,
            DeletePostHandler deletePostHandler,
            LikePostHandler likePostHandler,
            UnlikePostHandler unlikePostHandler,
            DetailPostHandler detailPostHandler,
            UploadPostImageHandler uploadPostImageHandler)
        {
            _handler = handler;
            _createPostHandler = createPostHandler;
            _updatePostHandler = updatePostHandler;
            _deletePostHandler = deletePostHandler;
            _likePostHandler = likePostHandler;
            _unlikePostHandler = unlikePostHandler;
            _detailPostHandler = detailPostHandler;
            _uploadPostImageHandler = uploadPostImageHandler;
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
        [HttpGet("mine")]
        [Authorize]
        public async Task<ActionResult<CommunityPostsResponseDto>> Mine([FromQuery] GetCommunityPostsQuery query, CancellationToken cancellation = default)
        {
            query.AuthorId = CurrentUserId;
            var result = await _handler.HandleAsync(query, true, cancellation);
            return Ok(result.Value);
        }

        [HttpGet("{id:long}")]
        [AllowAnonymous]
        public async Task<ActionResult<PostItemDto>> GetById(long id, CancellationToken cancellation = default)
        {

            var canManage = User.IsInRole("MANAGER") || User.IsInRole("ADMIN");
            var result = await _detailPostHandler.HandleAsync(id, canManage, cancellation);
            if (result.IsFailure)
            {
                return BadRequest(new { Message = result.Error });
            }
            return Ok(result.Value);
        }
        [HttpPost]
        [Authorize]
        public async Task<ActionResult<CreatePostResultDto>> Create([FromBody] CreatePostCommand command, CancellationToken cancellation = default)
        {
            if (string.IsNullOrWhiteSpace(CurrentUserId))
            {
                return Unauthorized();
            }
            var result = await _createPostHandler.HandleAsync(command, CurrentUserId, cancellation);
            if (result.IsFailure)
            {
                return BadRequest(new { Message = result.Error });
            }
            return CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value);
        }

        /// <summary>Tải ảnh đính kèm bài viết lên Cloudinary.</summary>
        [HttpPost("upload-image")]
        [Authorize]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UploadPostImage([FromForm] UploadPostImageRequest request, CancellationToken cancellationToken)
        {
            if (request?.File is null || request.File.Length == 0)
                return BadRequest(new { Message = "Vui lòng chọn file hình ảnh hợp lệ." });

            await using var stream = request.File.OpenReadStream();
            var command = new UploadPostImageCommand(stream, request.File.FileName, request.File.ContentType, request.File.Length);
            var result = await _uploadPostImageHandler.HandleAsync(command, cancellationToken);
            if (result.IsFailure)
            {
                return BadRequest(new { Message = result.Error });
            }
            return Ok(new
            {
                ImageUrl = result.Value,
                Message = "Tải ảnh lên thành công."
            });
        }

        [HttpPut("{id:long}")]
        [Authorize]
        public async Task<ActionResult> Update(long id, [FromBody] UpdatePostCommand command, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(CurrentUserId))
            {
                return Unauthorized();
            }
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
