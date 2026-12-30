using CampusJob.Application.Features.ShiftPairs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

/// <summary>Ghép hai đơn ứng tuyển thành cặp ca và bỏ ghép. Không đổi trạng thái đơn nào.</summary>
[ApiController]
[Route("api/job-seekers/me/shift-pairs")]
[Authorize(Policy = "JobSeekerOnly")]
public class ShiftPairsController : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(ShiftPairDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ShiftPairDto>> Create([FromBody] CreateShiftPairRequest request,
        [FromServices] CreateShiftPairHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request, cancellationToken);
        return Ok(result.Value);
    }

    [HttpDelete("{id:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(long id,
        [FromServices] DeleteShiftPairHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, cancellationToken);
        return NoContent();
    }
}
