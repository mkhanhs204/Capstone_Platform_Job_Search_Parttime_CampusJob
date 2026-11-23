namespace CampusJob.Application.Abstractions.ExternalServices;

public interface IRecruiterVerificationDocumentStorage
{
    Task<string> UploadAsync(
        Stream content,
        string format,
        string recruiterId,
        CancellationToken cancellationToken = default);

    Task DeleteUncommittedAsync(
        string reference,
        string recruiterId,
        CancellationToken cancellationToken = default);

    Task<ProtectedDocumentAccess> CreateReadAccessAsync(
        string reference,
        string recruiterId,
        bool download,
        CancellationToken cancellationToken = default);
}
