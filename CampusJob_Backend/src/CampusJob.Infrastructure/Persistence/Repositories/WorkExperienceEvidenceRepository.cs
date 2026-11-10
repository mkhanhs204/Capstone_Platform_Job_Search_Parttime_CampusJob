using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public sealed class WorkExperienceEvidenceRepository(CampusJobDbContext context) : IWorkExperienceEvidenceRepository
{
    public void Add(JobSeekerWorkExperienceEvidence evidence) => context.WorkExperienceEvidence.Add(evidence);
    public void Remove(JobSeekerWorkExperienceEvidence evidence) => context.WorkExperienceEvidence.Remove(evidence);
    public void EnqueueCleanup(WorkExperienceEvidenceCleanup cleanup) => context.WorkExperienceEvidenceCleanups.Add(cleanup);
    public async Task<IReadOnlyList<WorkExperienceEvidenceCleanup>> GetDueCleanupAsync(DateTime now, CancellationToken cancellationToken = default) =>
        await context.WorkExperienceEvidenceCleanups.Where(e => e.NextAttemptAtUtc <= now).OrderBy(e => e.NextAttemptAtUtc).ThenBy(e => e.Id).Take(25).ToListAsync(cancellationToken);
    public void RemoveCleanup(WorkExperienceEvidenceCleanup cleanup) => context.WorkExperienceEvidenceCleanups.Remove(cleanup);
}
