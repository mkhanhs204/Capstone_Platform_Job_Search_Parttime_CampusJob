namespace CampusJob.Application.Abstractions.ExternalServices;

public interface IWorkExperienceEvidenceStorage
{
    Task<string> UploadAsync(Stream content, string format, string owner, long experienceId, CancellationToken cancellationToken = default);
    Task DeleteAsync(string reference, string owner, long experienceId, CancellationToken cancellationToken = default);
    Task<ProtectedDocumentAccess> CreateReadAccessAsync(string reference, string owner, long experienceId, CancellationToken cancellationToken = default);
}
