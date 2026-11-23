using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IWorkExperienceEvidenceRepository
{
    void Add(JobSeekerWorkExperienceEvidence evidence);
    void Remove(JobSeekerWorkExperienceEvidence evidence);
    void EnqueueCleanup(WorkExperienceEvidenceCleanup cleanup);
    Task<IReadOnlyList<WorkExperienceEvidenceCleanup>> GetDueCleanupAsync(DateTime now, CancellationToken cancellationToken = default);
    void RemoveCleanup(WorkExperienceEvidenceCleanup cleanup);
}
