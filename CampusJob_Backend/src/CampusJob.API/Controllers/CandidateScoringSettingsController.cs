using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/admin/candidate-scoring-settings")]
[Authorize(Roles = "ADMIN")]
public sealed class CandidateScoringSettingsController(CandidateScoringSettingsHandler handler) : ControllerBase
{
    [HttpGet]
    public Task<CandidateScoringSettings> Get(CancellationToken cancellationToken) =>
        handler.GetAsync(cancellationToken);

    [HttpPut]
    public Task<CandidateScoringSettings> Update(
        [FromBody] CandidateScoringSettingsUpdate update, CancellationToken cancellationToken) =>
        handler.UpdateAsync(update, cancellationToken);
}
