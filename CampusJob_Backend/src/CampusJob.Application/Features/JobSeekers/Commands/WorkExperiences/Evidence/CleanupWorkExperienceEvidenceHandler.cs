using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.Evidence;

public sealed class CleanupWorkExperienceEvidenceHandler(IWorkExperienceEvidenceRepository evidence,
    IWorkExperienceEvidenceStorage storage, IUnitOfWork unit, IClock clock, ILogger<CleanupWorkExperienceEvidenceHandler> logger)
{
    public async Task HandleAsync(CancellationToken token = default)
    {
        var rows = await evidence.GetDueCleanupAsync(clock.UtcNow, token);
        foreach (var row in rows)
        {
            try
            {
                await storage.DeleteAsync(row.StorageReference, row.OwnerId, row.WorkExperienceId, token);
                evidence.RemoveCleanup(row);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch
            {
                row.Attempts = Math.Min(row.Attempts + 1, 20);
                row.NextAttemptAtUtc = clock.UtcNow.AddSeconds(Math.Min(3600, 30 * Math.Pow(2, row.Attempts)));
                logger.LogWarning("Evidence cleanup failed; a retry has been scheduled.");
            }
        }
        if (rows.Count > 0) await unit.SaveChangesAsync(token);
    }
}
