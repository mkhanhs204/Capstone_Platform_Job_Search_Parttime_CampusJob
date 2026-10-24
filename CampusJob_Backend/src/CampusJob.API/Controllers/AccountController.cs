using CampusJob.API.Contracts.Account;
using CampusJob.Application.Features.Account.Commands.UpdateProfile;
using CampusJob.Application.Features.Account.Commands.UploadAvatar;
using CampusJob.Application.Features.Account.DTOs;
using CampusJob.Application.Features.Account.Queries.GetMyProfile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AccountController : ControllerBase
{
    private readonly GetMyProfileHandler _getMyProfileHandler;
    private readonly UpdateMyProfileHandler _updateMyProfileHandler;
    private readonly UploadAvatarHandler _uploadAvatarHandler;

    public AccountController(
        GetMyProfileHandler getMyProfileHandler,
        UpdateMyProfileHandler updateMyProfileHandler,
        UploadAvatarHandler uploadAvatarHandler)
    {
        _getMyProfileHandler = getMyProfileHandler;
        _updateMyProfileHandler = updateMyProfileHandler;
        _uploadAvatarHandler = uploadAvatarHandler;
    }

    /// <summary>Xem thông tin hồ sơ tài khoản cá nhân của chính mình (UC-10).</summary>
    [HttpGet("profile")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserProfileDto>> GetMyProfile(CancellationToken cancellationToken)
    {
        var result = await _getMyProfileHandler.HandleAsync(new GetMyProfileQuery(), cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Cập nhật thông tin cá nhân: Họ tên, Ngày sinh, Giới tính, Số điện thoại (UC-11).</summary>
    [HttpPut("profile")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserProfileDto>> UpdateMyProfile(
        [FromBody] UpdateMyProfileCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _updateMyProfileHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Tải lên và cập nhật ảnh đại diện (Avatar) lên Cloudinary (UC-11).</summary>
    [HttpPost("avatar")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UploadAvatar(
        [FromForm] UploadAvatarRequest request,
        CancellationToken cancellationToken)
    {
        if (request?.File is null || request.File.Length == 0)
            return BadRequest(new { Message = "Please select a valid image file to upload." });

        await using var stream = request.File.OpenReadStream();
        var command = new UploadAvatarCommand(stream, request.File.FileName, request.File.ContentType, request.File.Length);

        var result = await _uploadAvatarHandler.HandleAsync(command, cancellationToken);
        return Ok(new
        {
            AvatarUrl = result.Value,
            Message = "Avatar updated successfully."
        });
    }
}
