using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OffersController : ControllerBase
{
    private readonly IApplicationRepository _applicationRepository;
    private readonly IUnitOfWork _unitOfWork;

    public OffersController(IApplicationRepository applicationRepository, IUnitOfWork unitOfWork)
    {
        _applicationRepository = applicationRepository;
        _unitOfWork = unitOfWork;
    }

    [HttpPost("{id:long}/accept")]
    public async Task<IActionResult> AcceptOffer(long id, CancellationToken cancellationToken)
    {
        var app = await _applicationRepository.GetByIdAsync(id, cancellationToken);
        if (app is null)
            return NotFound(new { Message = "Đơn ứng tuyển không tồn tại." });

        if (app.Status != ApplicationStatus.Offered)
            return BadRequest(new { Message = "Chỉ có thể đồng ý khi đơn ở trạng thái Được mời nhận việc (Offered)." });

        app.ChangeStatus(ApplicationStatus.Confirmed);
        app.ConfirmedAtUtc = DateTime.UtcNow;
        app.RespondedAtUtc = DateTime.UtcNow;
        app.StatusReason = "SEEKER_ACCEPTED_OFFER";

        await _applicationRepository.UpdateAsync(app, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Ok(new { Id = id, Status = "Confirmed" });
    }

    [HttpPost("{id:long}/reject")]
    public async Task<IActionResult> RejectOffer(long id, CancellationToken cancellationToken)
    {
        var app = await _applicationRepository.GetByIdAsync(id, cancellationToken);
        if (app is null)
            return NotFound(new { Message = "Đơn ứng tuyển không tồn tại." });

        if (app.Status != ApplicationStatus.Offered)
            return BadRequest(new { Message = "Chỉ có thể từ chối khi đơn ở trạng thái Được mời nhận việc (Offered)." });

        app.ChangeStatus(ApplicationStatus.Rejected);
        app.RespondedAtUtc = DateTime.UtcNow;
        app.StatusReason = "SEEKER_REJECTED_OFFER";

        await _applicationRepository.UpdateAsync(app, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Ok(new { Id = id, Status = "Rejected" });
    }
}
