using CampusJob.Application.Features.Packages.DTOs;
using CampusJob.Application.Features.Packages.Queries.GetPackagePurchaseDetail;
using CampusJob.Application.Features.Payments.DTOs;
using CampusJob.Application.Features.Payments.Queries.ExportTransactionsCsv;
using CampusJob.Application.Features.Payments.Queries.GetManagerTransactions;
using CampusJob.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/manager/transactions")]
[Authorize]
public class ManagerTransactionsController : ControllerBase
{
    private readonly GetManagerTransactionsHandler _getManagerTransactionsHandler;
    private readonly ExportTransactionsCsvHandler _exportTransactionsCsvHandler;
    private readonly GetPackagePurchaseDetailHandler _getPackagePurchaseDetailHandler;

    public ManagerTransactionsController(
        GetManagerTransactionsHandler getManagerTransactionsHandler,
        ExportTransactionsCsvHandler exportTransactionsCsvHandler,
        GetPackagePurchaseDetailHandler getPackagePurchaseDetailHandler)
    {
        _getManagerTransactionsHandler = getManagerTransactionsHandler;
        _exportTransactionsCsvHandler = exportTransactionsCsvHandler;
        _getPackagePurchaseDetailHandler = getPackagePurchaseDetailHandler;
    }

    /// <summary>
    /// Giám sát toàn bộ giao dịch mua gói dịch vụ trên nền tảng dành cho Manager (UC-66).
    /// Hỗ trợ tìm kiếm, lọc theo trạng thái, khoảng thời gian, nhà tuyển dụng và phân trang; kèm thống kê tổng quan doanh thu.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ManagerTransactionsResultDto>> GetTransactions(
        [FromQuery] string? search,
        [FromQuery] string? recruiterId,
        [FromQuery] PaymentStatus? status,
        [FromQuery] DateTime? fromDateUtc,
        [FromQuery] DateTime? toDateUtc,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var query = new GetManagerTransactionsQuery(
            search,
            recruiterId,
            status,
            fromDateUtc,
            toDateUtc,
            pageNumber,
            pageSize
        );

        var result = await _getManagerTransactionsHandler.HandleAsync(query, cancellationToken);
        if (result.IsFailure)
        {
            return BadRequest(new { Message = result.Error });
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Xem chi tiết một giao dịch mua gói cụ thể (UC-66 Detail Action).
    /// </summary>
    [HttpGet("{id:long}")]
    public async Task<ActionResult<PackagePurchaseDetailDto>> GetTransactionDetail(
        long id,
        CancellationToken cancellationToken = default)
    {
        var result = await _getPackagePurchaseDetailHandler.HandleAsync(
            new GetPackagePurchaseDetailQuery(id),
            cancellationToken
        );

        if (result.IsFailure)
        {
            return NotFound(new { Message = result.Error });
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Xuất báo cáo danh sách giao dịch đã lọc ra định dạng CSV (UC-66 Export CSV).
    /// </summary>
    [HttpGet("export-csv")]
    public async Task<IActionResult> ExportCsv(
        [FromQuery] string? search,
        [FromQuery] string? recruiterId,
        [FromQuery] PaymentStatus? status,
        [FromQuery] DateTime? fromDateUtc,
        [FromQuery] DateTime? toDateUtc,
        CancellationToken cancellationToken = default)
    {
        var query = new ExportTransactionsCsvQuery(
            search,
            recruiterId,
            status,
            fromDateUtc,
            toDateUtc
        );

        var result = await _exportTransactionsCsvHandler.HandleAsync(query, cancellationToken);
        if (result.IsFailure)
        {
            return BadRequest(new { Message = result.Error });
        }

        var fileName = $"transactions_report_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";
        return File(result.Value, "text/csv; charset=utf-8", fileName);
    }
}
