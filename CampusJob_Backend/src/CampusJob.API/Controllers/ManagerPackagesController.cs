using CampusJob.Application.Features.Packages.Commands.CreatePackage;
using CampusJob.Application.Features.Packages.Commands.DeletePackage;
using CampusJob.Application.Features.Packages.Commands.TogglePackageVisibility;
using CampusJob.Application.Features.Packages.Commands.UpdatePackage;
using CampusJob.Application.Features.Packages.DTOs;
using CampusJob.Application.Features.Packages.Queries.GetManagerPackageDetail;
using CampusJob.Application.Features.Packages.Queries.GetManagerPackages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/manager/packages")]
[Authorize(Roles = "MANAGER,ADMIN")]
public class ManagerPackagesController : ControllerBase
{
    private readonly CreatePackageHandler _createPackageHandler;
    private readonly UpdatePackageHandler _updatePackageHandler;
    private readonly DeletePackageHandler _deletePackageHandler;
    private readonly TogglePackageVisibilityHandler _togglePackageVisibilityHandler;
    private readonly GetManagerPackagesHandler _getManagerPackagesHandler;
    private readonly GetManagerPackageDetailHandler _getManagerPackageDetailHandler;

    public ManagerPackagesController(
        CreatePackageHandler createPackageHandler,
        UpdatePackageHandler updatePackageHandler,
        DeletePackageHandler deletePackageHandler,
        TogglePackageVisibilityHandler togglePackageVisibilityHandler,
        GetManagerPackagesHandler getManagerPackagesHandler,
        GetManagerPackageDetailHandler getManagerPackageDetailHandler)
    {
        _createPackageHandler = createPackageHandler;
        _updatePackageHandler = updatePackageHandler;
        _deletePackageHandler = deletePackageHandler;
        _togglePackageVisibilityHandler = togglePackageVisibilityHandler;
        _getManagerPackagesHandler = getManagerPackagesHandler;
        _getManagerPackageDetailHandler = getManagerPackageDetailHandler;
    }

    /// <summary>
    /// Tạo gói dịch vụ đăng tin mới dành cho Manager/Admin (UC-68).
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ManagerPackageDto>> CreatePackage(
        [FromBody] CreatePackageCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _createPackageHandler.HandleAsync(command, cancellationToken);
        return CreatedAtAction(nameof(GetPackageDetail), new { id = result.Value.Id }, result.Value);
    }

    /// <summary>
    /// Cập nhật thông tin gói dịch vụ đăng tin dành cho Manager/Admin (UC-69).
    /// </summary>
    [HttpPut("{id:long}")]
    public async Task<ActionResult<ManagerPackageDto>> UpdatePackage(
        [FromRoute] long id,
        [FromBody] UpdatePackageCommand command,
        CancellationToken cancellationToken)
    {
        command = command with { Id = id };
        var result = await _updatePackageHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>
    /// Chuyển đổi trạng thái hiển thị (Ẩn / Hiện) gói dịch vụ dành cho Manager/Admin (UC-70 / UC-71).
    /// </summary>
    [HttpPatch("{id:long}/visibility")]
    public async Task<ActionResult<ManagerPackageDto>> SetPackageVisibility(
        [FromRoute] long id,
        [FromBody] TogglePackageVisibilityCommand? command,
        CancellationToken cancellationToken)
    {
        var cmd = (command ?? new TogglePackageVisibilityCommand()) with { Id = id };
        var result = await _togglePackageVisibilityHandler.HandleAsync(cmd, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>
    /// Ẩn gói dịch vụ (ngừng bán) dành cho Manager/Admin (UC-70).
    /// </summary>
    [HttpPatch("{id:long}/hide")]
    public async Task<ActionResult<ManagerPackageDto>> HidePackage(
        [FromRoute] long id,
        CancellationToken cancellationToken)
    {
        var command = new TogglePackageVisibilityCommand(id, IsActive: false);
        var result = await _togglePackageVisibilityHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>
    /// Hiện gói dịch vụ (mở bán lại) dành cho Manager/Admin (UC-71).
    /// </summary>
    [HttpPatch("{id:long}/show")]
    public async Task<ActionResult<ManagerPackageDto>> ShowPackage(
        [FromRoute] long id,
        CancellationToken cancellationToken)
    {
        var command = new TogglePackageVisibilityCommand(id, IsActive: true);
        var result = await _togglePackageVisibilityHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>
    /// Xóa gói dịch vụ đăng tin (chỉ xóa được nếu gói chưa có giao dịch mua nào) dành cho Manager/Admin (UC-72).
    /// </summary>
    [HttpDelete("{id:long}")]
    public async Task<IActionResult> DeletePackage(
        [FromRoute] long id,
        CancellationToken cancellationToken)
    {
        await _deletePackageHandler.HandleAsync(new DeletePackageCommand(id), cancellationToken);
        return Ok(new { Message = "Service package deleted successfully." });
    }

    /// <summary>
    /// Xem chi tiết một gói dịch vụ (kể cả active hoặc inactive) trong không gian quản lý của Manager (UC-67).
    /// </summary>
    [HttpGet("{id:long}")]
    public async Task<ActionResult<ManagerPackageDto>> GetPackageDetail(
        long id,
        CancellationToken cancellationToken)
    {
        var result = await _getManagerPackageDetailHandler.HandleAsync(new GetManagerPackageDetailQuery(id), cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>
    /// Xem toàn bộ danh sách gói dịch vụ trong hệ thống dành cho Manager (UC-67).
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ManagerPackageDto>>> GetAllPackages(
        CancellationToken cancellationToken)
    {
        var result = await _getManagerPackagesHandler.HandleAsync(new GetManagerPackagesQuery(), cancellationToken);
        return Ok(result.Value);
    }
}
