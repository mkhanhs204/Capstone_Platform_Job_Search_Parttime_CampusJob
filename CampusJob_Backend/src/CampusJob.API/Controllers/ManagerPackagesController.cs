using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Packages.Commands.CreatePackage;
using CampusJob.Application.Features.Packages.Commands.DeletePackage;
using CampusJob.Application.Features.Packages.Commands.UpdatePackage;
using CampusJob.Application.Features.Packages.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/manager/packages")]
[Authorize]
public class ManagerPackagesController : ControllerBase
{
    private readonly CreatePackageHandler _createPackageHandler;
    private readonly UpdatePackageHandler _updatePackageHandler;
    private readonly DeletePackageHandler _deletePackageHandler;
    private readonly IPackageRepository _packageRepository;

    public ManagerPackagesController(
        CreatePackageHandler createPackageHandler,
        UpdatePackageHandler updatePackageHandler,
        DeletePackageHandler deletePackageHandler,
        IPackageRepository packageRepository)
    {
        _createPackageHandler = createPackageHandler;
        _updatePackageHandler = updatePackageHandler;
        _deletePackageHandler = deletePackageHandler;
        _packageRepository = packageRepository;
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
        if (result.IsFailure)
        {
            return BadRequest(new { Message = result.Error });
        }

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
        if (result.IsFailure)
        {
            return BadRequest(new { Message = result.Error });
        }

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
        var result = await _deletePackageHandler.HandleAsync(new DeletePackageCommand(id), cancellationToken);
        if (result.IsFailure)
        {
            return BadRequest(new { Message = result.Error });
        }

        return Ok(new { Message = "Xóa gói dịch vụ thành công." });
    }

    /// <summary>
    /// Xem chi tiết một gói dịch vụ (kể cả active hoặc inactive) trong không gian quản lý của Manager (UC-67).
    /// </summary>
    [HttpGet("{id:long}")]
    public async Task<ActionResult<ManagerPackageDto>> GetPackageDetail(
        long id,
        CancellationToken cancellationToken)
    {
        var package = await _packageRepository.GetByIdIncludeInactiveAsync(id, cancellationToken);
        if (package is null)
        {
            return NotFound(new { Message = $"Không tìm thấy gói dịch vụ với ID {id}." });
        }

        return Ok(new ManagerPackageDto(
            package.Id,
            package.Name,
            package.Price,
            package.NormalPostLimit,
            package.UrgentPostLimit,
            package.DurationDays,
            package.IsActive));
    }

    /// <summary>
    /// Xem toàn bộ danh sách gói dịch vụ trong hệ thống dành cho Manager (UC-67).
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ManagerPackageDto>>> GetAllPackages(
        CancellationToken cancellationToken)
    {
        var packages = await _packageRepository.GetAllPackagesAsync(cancellationToken);
        var dtos = packages.Select(p => new ManagerPackageDto(
            p.Id,
            p.Name,
            p.Price,
            p.NormalPostLimit,
            p.UrgentPostLimit,
            p.DurationDays,
            p.IsActive)).ToList();

        return Ok(dtos);
    }
}
